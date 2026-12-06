using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Orders.Api;

namespace Orders.Tests;

public class CheckoutTotalTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Checkout_shows_the_amount_due_for_gold_customers()
    {
        var total = await factory.CreateClient().GetFromJsonAsync<OrderTotal>("/orders/1002/total");
        Assert.Equal(new OrderTotal(1002, 364.71m, "AUD"), total);
    }
}
