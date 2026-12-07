using System.Globalization;
using System.Text.RegularExpressions;

public sealed class PriceTableTests
{
    static readonly Regex CSharpRate = new(
        """\["(?<model>gpt-[^"]+)"\] = \((?<input>\d+(?:\.\d+)?)m, (?<output>\d+(?:\.\d+)?)m\)""",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    static readonly Regex PythonRate = new(
        """["'](?<model>gpt-[^"']+)["']:\s*\((?<input>\d+(?:\.\d+)?),\s*(?<output>\d+(?:\.\d+)?)\)""",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    [Fact]
    public void Every_copy_of_the_token_price_table_charges_the_same_rate()
    {
        var tables = new (string Name, Dictionary<string, (decimal In, decimal Out)> Rates)[]
        {
            ("demos/shared/Usage.cs", CSharp(Repo.Read("demos", "shared", "Usage.cs"), "PricePerMillion")),
            ("demos/05-diagnose-harness/phased.cs", CSharp(Repo.Read("demos", "05-diagnose-harness", "phased.cs"), "PerMillion")),
            ("scripts/rehearse.sh", Python(Repo.Read("scripts", "rehearse.sh"), "price = {")),
            ("scripts/timeline/bridge.py", Python(Repo.Read("scripts", "timeline", "bridge.py"), "PRICES = {")),
        };

        var models = tables.SelectMany(table => table.Rates.Keys).Distinct().Order();
        List<string> problems = [];
        foreach (var model in models)
        {
            var priced = tables.Where(table => table.Rates.ContainsKey(model)).ToArray();
            if (priced.Length != tables.Length)
            {
                var missing = tables.Select(table => table.Name).Except(priced.Select(table => table.Name));
                problems.Add($"{model} is missing from {string.Join(", ", missing)}");
                continue;
            }
            var rate = priced[0].Rates[model];
            foreach (var table in priced.Skip(1))
            {
                if (table.Rates[model] != rate)
                    problems.Add($"{model} is {Format(rate)} in {priced[0].Name} and {Format(table.Rates[model])} in {table.Name}");
            }
        }

        Assert.True(problems.Count == 0, "Token prices diverged:\n" + string.Join("\n", problems));
    }

    static Dictionary<string, (decimal In, decimal Out)> CSharp(string text, string marker) =>
        Read(text, marker, CSharpRate);

    static Dictionary<string, (decimal In, decimal Out)> Python(string text, string marker) =>
        Read(text, marker, PythonRate);

    static Dictionary<string, (decimal In, decimal Out)> Read(string text, string marker, Regex rate)
    {
        var start = text.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"missing {marker}");
        var end = text.IndexOf('}', start);
        Assert.True(end > start, $"unclosed {marker}");
        Dictionary<string, (decimal In, decimal Out)> rates = [];
        foreach (Match match in rate.Matches(text[start..end]))
        {
            rates[match.Groups["model"].Value] = (
                decimal.Parse(match.Groups["input"].Value, CultureInfo.InvariantCulture),
                decimal.Parse(match.Groups["output"].Value, CultureInfo.InvariantCulture));
        }
        Assert.NotEmpty(rates);
        return rates;
    }

    static string Format((decimal In, decimal Out) rate) =>
        $"{rate.In.ToString(CultureInfo.InvariantCulture)}/{rate.Out.ToString(CultureInfo.InvariantCulture)}";
}
