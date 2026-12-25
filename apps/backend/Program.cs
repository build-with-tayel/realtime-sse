using System.Text.Json.Serialization;
using OrderTracker.Endpoints.Orders;
using OrderTracker.Interfaces.Orders;
using OrderTracker.OpenApi;
using OrderTracker.Services.Orders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<OrderEventBroadcaster>();
builder.Services.AddSingleton<OrderEventStreamWriter>();
builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();
builder.Services.AddOpenApi(options =>
    options.AddSchemaTransformer<ExampleSchemaTransformer>());
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Environment.IsStaging())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.RoutePrefix = "swagger";
        options.SwaggerEndpoint("/openapi/v1.json", "Order Tracker v1");
    });
}

app.MapGet("/health", () => TypedResults.Ok(new { status = "Healthy" }))
    .WithName("GetHealth")
    .WithSummary("Check API health")
    .WithDescription("Returns a small response when the API is ready to accept requests.")
    .WithTags("Health")
    .Produces(StatusCodes.Status200OK);

app.MapCreateOrderEndpoint();
app.MapGetOrderEndpoint();
app.MapAdvanceOrderEndpoint();
app.MapStreamOrderEndpoint();

app.Run();

public partial class Program;
