namespace Orders.Api;

public sealed record Customer(int Id, string Name, string Tier);

public sealed record OrderLine(string Sku, int Quantity, decimal UnitPrice, bool GstExempt = false);

public sealed record Order(int Id, int CustomerId, IReadOnlyList<OrderLine> Lines);

public sealed record OrderDetails(int OrderId, int CustomerId, IReadOnlyList<OrderLine> Lines);

public sealed record OrderTotal(int OrderId, decimal Amount, string Currency);
