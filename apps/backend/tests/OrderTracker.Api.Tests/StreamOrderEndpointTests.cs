using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace OrderTracker.Api.Tests;

public sealed class StreamOrderEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;

    public StreamOrderEndpointTests(WebApplicationFactory<Program> factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task StreamOrder_ReceivesAdvancesAndCompletesOnDelivery()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        CancellationToken token = timeout.Token;
        using HttpResponseMessage created = await _client.PostAsync("/orders", null, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using JsonDocument payload = JsonDocument.Parse(await created.Content.ReadAsStringAsync(token));
        string id = payload.RootElement.GetProperty("id").GetString()!;

        using HttpResponseMessage response = await _client.GetAsync(
            $"/orders/{id}/stream", HttpCompletionOption.ResponseHeadersRead, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);

        await using Stream stream = await response.Content.ReadAsStreamAsync(token);
        using var reader = new StreamReader(stream);
        string[] statuses = ["Placed", "Preparing", "OnTheWay", "Delivered"];

        for (int version = 0; version < statuses.Length; version++)
        {
            if (version > 0)
            {
                using HttpResponseMessage advanced = await _client.PostAsync($"/orders/{id}/advance", null, token);
                Assert.Equal(HttpStatusCode.OK, advanced.StatusCode);
            }

            Assert.Equal($"id: {version}", await reader.ReadLineAsync(token));
            Assert.Equal("event: order-status", await reader.ReadLineAsync(token));
            Assert.Equal("retry: 3000", await reader.ReadLineAsync(token));
            string? data = await reader.ReadLineAsync(token);
            Assert.NotNull(data);
            Assert.StartsWith("data: ", data);
            using JsonDocument order = JsonDocument.Parse(data[6..]);
            Assert.Equal(id, order.RootElement.GetProperty("id").GetString());
            Assert.Equal(statuses[version], order.RootElement.GetProperty("status").GetString());
            Assert.Equal(version, order.RootElement.GetProperty("version").GetInt32());
            Assert.Equal(string.Empty, await reader.ReadLineAsync(token));
        }

        Assert.Null(await reader.ReadLineAsync(token));
    }

    [Fact]
    public async Task StreamOrder_UnknownOrderReturnsNotFound()
    {
        using HttpResponseMessage response = await _client.GetAsync("/orders/unknown/stream");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
