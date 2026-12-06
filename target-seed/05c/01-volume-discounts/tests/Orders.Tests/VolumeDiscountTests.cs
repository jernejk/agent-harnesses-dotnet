using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Orders.Api;

namespace Orders.Tests;

public class VolumeDiscountTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Bulk_order_matches_the_checkout_quote()
    {
        var total = await factory.CreateClient().GetFromJsonAsync<OrderTotal>("/orders/1004/total");
        Assert.Equal(new OrderTotal(1004, 108.90m, "AUD"), total);
    }
}
