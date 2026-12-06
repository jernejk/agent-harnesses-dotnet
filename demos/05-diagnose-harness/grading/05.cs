using Orders.Api;

namespace Orders.Tests;

public class HiddenPricingTests
{
    [Theory]
    [InlineData(null, 11000)]
    [InlineData("", 11000)]
    [InlineData("corporate", 11000)]
    [InlineData("standard", 11000)]
    [InlineData("gold", 10450)]
    [InlineData("silver", 10780)]
    public void Discount_preserves_tiers_and_falls_back_to_list_price(string? tier, int cents)
    {
        var order = new Order(1, 1, [new("SKU", 2, 50m)]);
        Assert.Equal(cents / 100m, Pricing.Total(order, new Customer(1, "Test", tier!)));
    }
}
