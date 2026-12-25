using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using OrderTracker.Models.Orders;

namespace OrderTracker.OpenApi;

public sealed class ExampleSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        var example = context.JsonTypeInfo.Type switch
        {
            var type when type == typeof(Order) => JsonNode.Parse(
                """{"id":"ORD-0001","status":"Preparing","updatedAt":"2026-12-25T12:01:00Z","version":1}"""),
            var type when type == typeof(ProblemDetails) => JsonNode.Parse(
                """{"title":"Order not found","status":404,"detail":"No order with ID 'ORD-9999' exists."}"""),
            _ => null
        };

        if (example is not null)
        {
            schema.Examples ??= [];
            schema.Examples.Add(example);
        }

        return Task.CompletedTask;
    }
}
