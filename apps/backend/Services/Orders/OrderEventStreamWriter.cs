using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using OrderTracker.Models.Orders;

namespace OrderTracker.Services.Orders;

public sealed class OrderEventStreamWriter(IOptions<JsonOptions> jsonOptions)
{
    private static readonly TimeSpan HeartbeatInterval = TimeSpan.FromSeconds(15);
    private const int RetryMilliseconds = 3000;

    public async Task WriteAsync(
        HttpContext context,
        IAsyncEnumerable<Order> orders)
    {
        HttpResponse response = context.Response;
        response.ContentType = "text/event-stream";
        response.Headers.CacheControl = "no-cache";
        response.Headers["X-Accel-Buffering"] = "no";
        context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        CancellationToken token = cancellation.Token;
        await using IAsyncEnumerator<Order> subscriber = orders.GetAsyncEnumerator(token);
        Task<bool>? pending = null;

        try
        {
            while (!token.IsCancellationRequested)
            {
                pending ??= subscriber.MoveNextAsync().AsTask();
                bool hasOrder;
                try
                {
                    hasOrder = await pending.WaitAsync(HeartbeatInterval, token);
                }
                catch (TimeoutException)
                {
                    // Keep the same pending read while sending a comment, which dispatches no event.
                    await response.WriteAsync(": heartbeat\n\n", token);
                    await response.Body.FlushAsync(token);
                    continue;
                }

                pending = null;
                if (!hasOrder)
                {
                    break;
                }

                await response.WriteAsync(FormatEvent(subscriber.Current), token);
                await response.Body.FlushAsync(token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Client disconnected.
        }
        finally
        {
            // A pending MoveNext must finish before the enumerator can be disposed.
            await cancellation.CancelAsync();
            if (pending is not null)
            {
                try
                {
                    await pending;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                }
            }
        }
    }

    public string FormatEvent(Order order)
    {
        string json = JsonSerializer.Serialize(order, jsonOptions.Value.SerializerOptions);
        string data = string.Join("\n", json.Split('\n').Select(line => $"data: {line.TrimEnd('\r')}"));
        return FormattableString.Invariant($"id: {order.Version}\nevent: order-status\nretry: {RetryMilliseconds}\n{data}\n\n");
    }
}
