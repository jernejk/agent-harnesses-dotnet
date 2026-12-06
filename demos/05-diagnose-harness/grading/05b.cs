using Orders.Api;

namespace Orders.Tests;

public class HiddenPricingTests
{
    [Theory]
    [InlineData("gold", 1, 15, 1, 20, 35)]
    [InlineData("silver", 1, 18, 1, 2, 21)]
    [InlineData("standard", 1, 5, 1, 1, 7)]
    [InlineData("corporate", 1, 10000, 1, 4000, 15000)]
    [InlineData(null, 1, 15, 0, 0, 17)]
    [InlineData("gold", 2, 1990, 3, 835, 6539)]
    [InlineData("silver", 0, 0, 1, 2230, 2185)]
    public void Total_applies_discount_and_gst_then_rounds_once(string? tier,
        int taxableQuantity, int taxableCents, int exemptQuantity, int exemptCents, int cents)
    {
        List<OrderLine> lines = [];
        if (taxableQuantity > 0) lines.Add(new("TAXABLE", taxableQuantity, taxableCents / 100m));
        if (exemptQuantity > 0) lines.Add(new("EXEMPT", exemptQuantity, exemptCents / 100m, true));
        var order = new Order(1, 1, lines);
        Assert.Equal(cents / 100m, Pricing.Total(order, new Customer(1, "Test", tier!)));
    }

    [Fact]
    public void Empty_order_totals_zero() =>
        Assert.Equal(0m, Pricing.Total(new Order(1, 1, []), new Customer(1, "Test", "gold")));
}
