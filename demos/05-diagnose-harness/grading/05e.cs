using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Orders.Api;

namespace Orders.Tests;

public class HiddenPricingTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData(1004, 11000)]
    [InlineData(1005, 9500)]
    [InlineData(1002, 36471)]
    public async Task Checkout_uses_the_appropriate_customer_rate(int orderId, int cents)
    {
        var total = await factory.CreateClient().GetFromJsonAsync<OrderTotal>($"/orders/{orderId}/total");
        Assert.Equal(new OrderTotal(orderId, cents / 100m, "AUD"), total);
    }

    [Fact]
    public async Task Missing_orders_are_not_guest_checkouts()
    {
        using var response = await factory.CreateClient().GetAsync("/orders/9999/total");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
