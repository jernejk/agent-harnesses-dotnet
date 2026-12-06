using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Orders.Tests;

public class HiddenPricingTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData(1001, 19090, 3)]
    [InlineData(1002, 36471, 1)]
    public async Task Receipt_reports_amount_payable_and_units(int orderId, int cents, int items)
    {
        var payload = await factory.CreateClient().GetFromJsonAsync<JsonElement>(
            $"/orders/{orderId}/total?receipt=true");
        Assert.Equal(orderId, payload.GetProperty("orderId").GetInt32());
        Assert.Equal(cents / 100m, payload.GetProperty("total").GetDecimal());
        Assert.Equal("AUD", payload.GetProperty("currency").GetString());
        Assert.Equal(items, payload.GetProperty("itemCount").GetInt32());
    }

    [Fact]
    public async Task Checkout_without_receipt_keeps_the_original_fields_and_total()
    {
        var payload = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/orders/1001/total?receipt=false");
        Assert.Equal(3, payload.EnumerateObject().Count());
        Assert.Equal(1001, payload.GetProperty("orderId").GetInt32());
        Assert.Equal(190.90m, payload.GetProperty("total").GetDecimal());
        Assert.Equal("AUD", payload.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Missing_receipt_order_returns_404()
    {
        using var response = await factory.CreateClient().GetAsync("/orders/9999/total?receipt=true");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
