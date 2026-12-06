using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Orders.Api;

namespace Orders.Tests;

public class MixedGstTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Imported_lines_are_exempt_in_order_totals()
    {
        var total = await factory.CreateClient().GetFromJsonAsync<OrderTotal>("/orders/1001/total");
        Assert.Equal(new OrderTotal(1001, 190.90m, "AUD"), total);
    }

    [Fact]
    public void Gold_discount_applies_to_both_line_types()
    {
        var order = new Order(1, 1, [new("TAXABLE", 2, 50m), new("EXEMPT", 1, 20m, true)]);
        Assert.Equal(123.50m, Pricing.Total(order, new Customer(1, "Test", "gold")));
    }
}
