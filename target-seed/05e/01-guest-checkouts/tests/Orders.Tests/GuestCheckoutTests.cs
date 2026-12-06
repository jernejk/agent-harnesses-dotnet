using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Orders.Api;

namespace Orders.Tests;

public class GuestCheckoutTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Guest_order_matches_the_receipt()
    {
        var total = await factory.CreateClient().GetFromJsonAsync<OrderTotal>("/orders/1004/total");
        Assert.Equal(new OrderTotal(1004, 110.00m, "AUD"), total);
    }
}
