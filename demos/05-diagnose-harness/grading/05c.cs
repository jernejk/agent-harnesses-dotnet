using Orders.Api;

namespace Orders.Tests;

public class HiddenPricingTests
{
    [Theory]
    [InlineData(4, 8800)]
    [InlineData(5, 10890)]
    [InlineData(6, 13068)]
    [InlineData(9, 19602)]
    [InlineData(10, 21560)]
    [InlineData(11, 23716)]
    public void Volume_rate_switches_at_the_documented_unit_count(int units, int cents)
    {
        var order = new Order(1, 1, [new("TAXABLE", units, 20m)]);
        Assert.Equal(cents / 100m, Pricing.Total(order, new Customer(1, "Test", "standard")));
    }

    [Fact]
    public void Volume_counts_exempt_lines_and_stacks_with_the_customer_rate()
    {
        var order = new Order(1, 1, [new("TAXABLE", 5, 10m), new("EXEMPT", 5, 10m, true)]);
        Assert.Equal(97.65m, Pricing.Total(order, new Customer(1, "Test", "gold")));
    }
}
