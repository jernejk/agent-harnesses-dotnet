namespace Orders.Api;

public static class Pricing
{
    public const decimal GstRate = 0.10m;

    static readonly Dictionary<string, decimal> TierDiscounts = new()
    {
        ["gold"] = 0.05m,
        ["silver"] = 0.02m,
    };

    public static decimal Total(Order order, Customer customer)
    {
        var subtotal = order.Lines.Sum(line => line.Quantity * line.UnitPrice);
        var units = order.Lines.Sum(line => line.Quantity);
        var discount = TierDiscounts.GetValueOrDefault(customer.Tier ?? string.Empty) + VolumeDiscount(units);
        var discounted = subtotal * (1 - discount);
        var taxable = order.Lines.Where(line => !line.GstExempt).Sum(line => line.Quantity * line.UnitPrice);
        var gst = taxable * (1 - discount) * GstRate;
        return Math.Round(discounted + gst, 2, MidpointRounding.AwayFromZero);
    }

    static decimal VolumeDiscount(int units) => units switch
    {
        >= 10 => 0.02m,
        >= 5 => 0.01m,
        _ => 0m,
    };
}
