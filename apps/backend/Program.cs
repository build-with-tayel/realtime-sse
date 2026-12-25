using System.Text.Json.Serialization;
using OrderTracker.Endpoints.Orders;
using OrderTracker.Interfaces.Orders;
using OrderTracker.Services.Orders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<OrderEventBroadcaster>();
builder.Services.AddSingleton<IOrderStore, InMemoryOrderStore>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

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
