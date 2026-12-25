using Microsoft.AspNetCore.Http.HttpResults;
using OrderTracker.Interfaces.Orders;
using OrderTracker.Models.Orders;
using OrderTracker.Services.Orders;

namespace OrderTracker.Endpoints.Orders;

public static class StreamOrderEndpoint
{
    public static IEndpointRouteBuilder MapStreamOrderEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/orders/{id}/stream", StreamOrder)
            .WithName("StreamOrder")
            .WithSummary("Stream order updates")
            .WithDescription("Sends the current order snapshot followed by order-status events until delivery or disconnection.")
            .WithTags("Orders", "Server-Sent Events")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static Results<ServerSentEventsResult<Order>, ProblemHttpResult> StreamOrder(
        string id,
        IOrderStore store,
        OrderEventBroadcaster broadcaster,
        CancellationToken cancellationToken)
    {
        if (!store.TryGet(id, out _))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Order not found",
                detail: $"No order with ID '{id}' exists.");
        }

        return TypedResults.ServerSentEvents(
            broadcaster.SubscribeAsync(id, cancellationToken),
            eventType: "order-status");
    }
}
