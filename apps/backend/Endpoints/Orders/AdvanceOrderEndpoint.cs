using Microsoft.AspNetCore.Http.HttpResults;
using OrderTracker.Interfaces.Orders;
using OrderTracker.Models.Orders;

namespace OrderTracker.Endpoints.Orders;

public static class AdvanceOrderEndpoint
{
    public static IEndpointRouteBuilder MapAdvanceOrderEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/orders/{id}/advance", AdvanceOrder)
            .WithName("AdvanceOrder")
            .WithSummary("Advance an order")
            .WithDescription("Moves an order to its next lifecycle state and increments its version. Delivered orders remain delivered.")
            .WithTags("Orders")
            .Produces<Order>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static Results<Ok<Order>, ProblemHttpResult> AdvanceOrder(
        string id,
        IOrderStore store)
    {
        return store.TryAdvance(id, out Order? order) && order is not null
            ? TypedResults.Ok(order)
            : TypedResults.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Order not found",
                detail: $"No order with ID '{id}' exists.");
    }
}
