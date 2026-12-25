using Microsoft.AspNetCore.OpenApi;
using OrderTracker.Interfaces.Orders;
using OrderTracker.OpenApi;
using OrderTracker.Services.Orders;

namespace OrderTracker.Endpoints.Orders;

public static class StreamOrderEndpoint
{
    public static IEndpointRouteBuilder MapStreamOrderEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/orders/{id}/stream", StreamOrder)
            .WithName("StreamOrder")
            .WithSummary("Stream order updates")
            .WithDescription("""
                Sends the current order snapshot followed by order-status events with version IDs, a 3000 ms retry hint and heartbeat comments after 15 seconds of inactivity. The stream ends on delivery or disconnection.

                Use Swagger UI to create and advance orders. To watch events as they arrive, run:

                ```bash
                curl -N http://localhost:5063/orders/ORD-0001/stream
                ```

                Replace ORD-0001 with the ID returned by POST /orders. On reconnection, the server sends the current snapshot.
                """)
            .WithTags("Orders", "Server-Sent Events")
            .Produces<string>(StatusCodes.Status200OK, contentType: "text/event-stream")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .AddOpenApiOperationTransformer(SseOperationExample.TransformAsync);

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
