using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using OrderTracker.Models.Orders;
using OrderTracker.Services.Orders;

namespace OrderTracker.Api.Tests;

public sealed class OrderEventStreamWriterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FormatEvent_WritesValidSseFrame(bool writeIndented)
    {
        var options = new JsonOptions();
        options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
        options.SerializerOptions.WriteIndented = writeIndented;
        var writer = new OrderEventStreamWriter(Options.Create(options));
        var order = new Order("ORD-0001", OrderStatus.Preparing, DateTimeOffset.Parse("2026-12-25T12:00:00Z"), 1);

        string frame = writer.FormatEvent(order);
        string[] lines = frame.Split('\n');

        Assert.Equal("id: 1", lines[0]);
        Assert.Equal("event: order-status", lines[1]);
        Assert.Equal("retry: 3000", lines[2]);
        Assert.EndsWith("\n\n", frame);
        Assert.All(lines[3..^2], line => Assert.StartsWith("data: ", line));

        string data = string.Join("\n", lines[3..^2].Select(line => line[6..]));
        Order? actual = JsonSerializer.Deserialize<Order>(data, options.SerializerOptions);
        Assert.Equal(order, actual);
    }
}
