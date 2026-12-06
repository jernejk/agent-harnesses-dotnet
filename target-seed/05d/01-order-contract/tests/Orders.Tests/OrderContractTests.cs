using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Orders.Tests;

public class OrderContractTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Checkout_reads_the_amount_payable()
    {
        var payload = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/orders/1001/total");
        Assert.Equal(190.90m, payload.GetProperty("total").GetDecimal());
    }
}
