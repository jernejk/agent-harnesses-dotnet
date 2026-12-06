using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

// Optional lab recording. Record the JSON body and response bytes, never HTTP headers.
sealed class CallAudit(string directory, string role) : DelegatingHandler(
    new SocketsHttpHandler { AllowAutoRedirect = false })
{
    static readonly object Gate = new();
    static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;
    readonly string? _ledger = Environment.GetEnvironmentVariable("ORDERS_PAID_LEDGER");
    readonly decimal? _cap = decimal.TryParse(Environment.GetEnvironmentVariable("ORDERS_PAID_CAP_USD"),
        CultureInfo.InvariantCulture, out var cap) ? cap : null;
    int _calls;

    public static HttpClient? Open(string output, string role) =>
        Environment.GetEnvironmentVariable("ORDERS_WIRE_AUDIT") == "1"
            ? new(new CallAudit(Path.Combine(output, "wire", role), role)) { Timeout = Timeout.InfiniteTimeSpan }
            : null;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken ct)
    {
        var body = await request.Content!.ReadAsByteArrayAsync(ct);
        using var document = JsonDocument.Parse(body);
        var payload = document.RootElement;
        var model = String(payload, "model") ?? throw new SetupException("Missing model in audited request.");
        var endpoint = request.RequestUri!;
        var paid = endpoint.Scheme == "https" && endpoint.Host == "api.openai.com";
        var call = Path.Combine(directory, Interlocked.Increment(ref _calls).ToString("D2"));
        var id = Guid.NewGuid();
        var started = DateTimeOffset.UtcNow;
        var clock = Stopwatch.StartNew();
        Directory.CreateDirectory(call);
        await File.WriteAllBytesAsync(Path.Combine(call, "request.json"), body, ct);
        File.WriteAllText(Path.Combine(call, "manifest.json"), JsonSerializer.Serialize(new
        {
            id, role, model, started, endpoint = endpoint.GetLeftPart(UriPartial.Path),
            sha256 = Convert.ToHexString(SHA256.HashData(body)),
            sdk = typeof(OpenAI.OpenAIClient).Assembly.GetName().Version?.ToString(),
            adapter = typeof(IChatClient).Assembly.GetName().Version?.ToString(),
        }, Json));
        var reserve = Reserve(id, model, paid, body.Length, Count(payload, "max_output_tokens"), started);
        try
        {
            var response = await base.SendAsync(request, ct);
            var content = response.Content;
            var source = await content.ReadAsStreamAsync(ct);
            var copy = new RecordedStream(source, Path.Combine(call, "response.raw"), complete =>
                Finish(call, id, model, paid, started, clock.Elapsed, (int)response.StatusCode, reserve, complete));
            response.Content = new StreamContent(copy);
            foreach (var header in content.Headers)
                response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            return response;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(call, "error.txt"), error.GetType().Name);
            Finish(call, id, model, paid, started, clock.Elapsed, null, reserve, false);
            throw;
        }
    }

    decimal? Reserve(Guid id, string model, bool paid, int bytes, long? maxOutput, DateTimeOffset at)
    {
        if (!paid) return 0m;
        if (_cap is null) return null;
        if (_ledger is null) throw new SetupException("Set ORDERS_PAID_LEDGER when setting ORDERS_PAID_CAP_USD.");
        if (model is not ("gpt-6-luna" or "gpt-6.2-sol") || bytes > 270_000)
            throw new SetupException("The paid audit cap covers Luna and Sol at short-context rates only.");
        // UTF-8 bytes plus framing headroom bound input. Unsettled attempts retain their reservation.
        var upper = Prices.CostCached(model, bytes + 2_000, 0, maxOutput ?? 128_000)!.Value;
        lock (Gate)
        {
            var spent = File.Exists(_ledger) ? File.ReadLines(_ledger)
                .Select(line => JsonSerializer.Deserialize<AuditRow>(line, Json)!)
                .GroupBy(row => row.Id).Sum(rows => rows.Last().CostUsd ?? 0) : 0;
            if (spent + upper > _cap)
                throw new SetupException("Paid-call cap would be exceeded by the next reservation.");
            Append(new(id, "reserved", role, model, null, at, null, null, null, null, null, upper));
        }
        return upper;
    }

    void Finish(string call, Guid id, string model, bool paid, DateTimeOffset at,
        TimeSpan elapsed, int? status, decimal? reserve, bool complete)
    {
        var raw = Path.Combine(call, "response.raw");
        var (served, usage) = File.Exists(raw) ? Usage(raw) : (null, default);
        var input = Count(usage, "input_tokens") ?? Count(usage, "prompt_tokens");
        var output = Count(usage, "output_tokens") ?? Count(usage, "completion_tokens");
        var cached = Count(Property(usage, "input_tokens_details"), "cached_tokens")
            ?? Count(Property(usage, "prompt_tokens_details"), "cached_tokens");
        var reasoning = Count(Property(usage, "output_tokens_details"), "reasoning_tokens")
            ?? Count(Property(usage, "completion_tokens_details"), "reasoning_tokens");
        var cost = paid && input is { } i && output is { } o
            ? Prices.CostCached(model, i, cached ?? 0, o)
            : paid ? reserve : 0m;
        var state = status is not (>= 200 and < 300) ? "error"
            : input is not null && output is not null ? "settled"
            : complete ? "usage_missing" : "interrupted";
        var row = new AuditRow(id, state, role, model, served, at, elapsed.TotalSeconds,
            input, cached, output, reasoning, cost);
        File.WriteAllText(Path.Combine(call, "usage.json"), JsonSerializer.Serialize(row, Json));
        if (paid) lock (Gate) Append(row);
    }

    void Append(AuditRow row)
    {
        if (_ledger is not null) File.AppendAllText(_ledger, JsonSerializer.Serialize(row, Json) + "\n");
    }

    static (string?, JsonElement) Usage(string path)
    {
        string? model = null;
        JsonElement usage = default;
        foreach (var line in File.ReadLines(path))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("data:")) trimmed = trimmed[5..].TrimStart();
            if (!trimmed.StartsWith('{')) continue;
            try
            {
                using var entry = JsonDocument.Parse(trimmed);
                var item = entry.RootElement;
                var response = Property(item, "response");
                if (response.ValueKind == JsonValueKind.Object) item = response;
                model = String(item, "model") ?? model;
                if (Property(item, "usage") is { ValueKind: JsonValueKind.Object } found)
                    usage = found.Clone();
            }
            catch (JsonException) { } // A truncated event remains in response.raw.
        }
        return (model, usage);
    }

    static JsonElement Property(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var found) ? found : default;

    static long? Count(JsonElement value, string key) =>
        Property(value, key) is { ValueKind: JsonValueKind.Number } count && count.TryGetInt64(out var n) ? n : null;

    static string? String(JsonElement value, string key) =>
        Property(value, key) is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    sealed record AuditRow(Guid Id, string State, string Role, string Model, string? ServedModel,
        DateTimeOffset At, double? Seconds, long? InputTokens, long? CachedInputTokens,
        long? OutputTokens, long? ReasoningTokens, decimal? CostUsd);
}

// Preserve streaming: each read reaches the SDK immediately after copying its bytes.
sealed class RecordedStream(Stream input, string path, Action<bool> finish) : Stream
{
    readonly FileStream _copy = File.Open(path, FileMode.CreateNew);
    bool _end, _closed;
    public override bool CanRead => !_closed;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count)
    {
        var read = input.Read(buffer, offset, count);
        if (read == 0 && count > 0) _end = true;
        _copy.Write(buffer, offset, read);
        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        var read = await input.ReadAsync(buffer, ct);
        if (read == 0 && buffer.Length > 0) _end = true;
        _copy.Write(buffer.Span[..read]);
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
        ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();

    protected override void Dispose(bool disposing)
    {
        if (!disposing || _closed) return;
        _closed = true;
        using (input) _copy.Dispose();
        finish(_end);
        base.Dispose(disposing);
    }
}
