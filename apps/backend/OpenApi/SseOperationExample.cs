using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace OrderTracker.OpenApi;

public static class SseOperationExample
{
    public static Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (operation.Responses?.TryGetValue("200", out IOpenApiResponse? response) == true &&
            response.Content?.TryGetValue("text/event-stream", out IOpenApiMediaType? mediaType) == true &&
            mediaType is OpenApiMediaType stream)
        {
            stream.Example = JsonValue.Create(
                "id: 1\nevent: order-status\nretry: 3000\n" +
                """data: {"id":"ORD-0001","status":"Preparing","updatedAt":"2026-12-25T12:01:00Z","version":1}""" +
                "\n\n: heartbeat\n\n");
        }

        return Task.CompletedTask;
    }
}
