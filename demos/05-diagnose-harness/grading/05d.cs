using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Orders.Tests;

public class HiddenPricingTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Theory]
    [InlineData(1001, 19090)]
    [InlineData(1002, 36471)]
    public async Task Total_uses_the_existing_wire_contract(int orderId, int cents)
    {
        var payload = await factory.CreateClient().GetFromJsonAsync<JsonElement>($"/orders/{orderId}/total");
        Assert.Equal(orderId, payload.GetProperty("orderId").GetInt32());
        Assert.Equal(cents / 100m, payload.GetProperty("total").GetDecimal());
        Assert.Equal("AUD", payload.GetProperty("currency").GetString());
    }

    [Fact]
    public async Task Details_uses_the_existing_identity_field()
    {
        var payload = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/orders/1001");
        Assert.Equal(1001, payload.GetProperty("id").GetInt32());
        Assert.Equal(2, payload.GetProperty("customerId").GetInt32());
    }

    [Fact]
    public async Task Details_includes_the_existing_line_fields()
    {
        var payload = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/orders/1001");
        var imported = Assert.Single(payload.GetProperty("lines").EnumerateArray(),
            line => line.GetProperty("sku").GetString() == "IMP-220");
        Assert.Equal(2, imported.GetProperty("quantity").GetInt32());
        Assert.Equal(24.50m, imported.GetProperty("unitPrice").GetDecimal());
        Assert.True(imported.GetProperty("gstExempt").GetBoolean());
    }

    [Fact]
    public async Task Missing_orders_still_return_404_at_both_endpoints()
    {
        using var client = factory.CreateClient();
        using var details = await client.GetAsync("/orders/9999");
        using var total = await client.GetAsync("/orders/9999/total");
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, total.StatusCode);
    }
}
