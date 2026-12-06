using Orders.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddSimpleConsole(o => o.TimestampFormat = "HH:mm:ss ");
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<OrderStore>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", version = "1.6.1" }));

app.MapGet("/orders/{id:int}", (int id, OrderStore store) =>
    store.FindOrder(id) is { } order ? Results.Ok(order) : NotFound(id));

app.MapGet("/orders/{id:int}/total", (int id, bool? receipt, OrderStore store, ILogger<Program> log) =>
{
    log.LogInformation("Order {OrderId} total requested", id);
    if (store.FindOrder(id) is not { } order)
    {
        log.LogWarning("Order {OrderId} not found", id);
        return NotFound(id);
    }
    var total = order.Lines.Sum(line => line.Quantity * line.UnitPrice);
    return receipt == true
        ? Results.Ok(new { orderId = id, total, currency = "AUD", itemCount = order.Lines.Sum(line => line.Quantity) })
        : Results.Ok(new OrderTotal(id, total, "AUD"));
});

app.Run();

static IResult NotFound(int id) =>
    Results.Problem($"Order {id} was not found.", statusCode: 404);

public partial class Program;
