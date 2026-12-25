using OrderTracker.Interfaces.Orders;
using OrderTracker.Services.Orders;

namespace OrderTracker.Endpoints.Orders;

public static class StreamOrderEndpoint
{
    public static IEndpointRouteBuilder MapStreamOrderEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/orders/{id}/stream", StreamOrder)
            .WithName("StreamOrder")
            .WithSummary("Stream order updates")
            .WithDescription("Sends the current order snapshot followed by order-status events with version IDs, a 3000 ms retry hint and heartbeat comments after 15 seconds of inactivity. The stream ends on delivery or disconnection.")
            .WithTags("Orders", "Server-Sent Events")
            .Produces<string>(StatusCodes.Status200OK, contentType: "text/event-stream")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> StreamOrder(
        string id,
        IOrderStore store,
        OrderEventBroadcaster broadcaster,
        OrderEventStreamWriter streamWriter,
        HttpContext context)
    {
        if (!store.TryGet(id, out _))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Order not found",
                detail: $"No order with ID '{id}' exists.");
        }

        await streamWriter.WriteAsync(context, broadcaster.SubscribeAsync(id));
        return TypedResults.Empty;
    }
}
