# Real-time from server to client: Server-Sent Events

This educational demo tracks an order through `Placed → Preparing → OnTheWay → Delivered` using Server-Sent Events (SSE).

The client opens an HTTP event stream and the server sends order updates over that connection as they happen. The client continues to use ordinary HTTP requests to create orders.

This is the third implementation in the series. It uses the same .NET 11 order domain and Expo mobile client so the communication techniques can be compared directly.

## Infrastructure

The Bicep templates in `infra/` define separate dev, staging and prod environments. Each uses a single Linux B1 App Service instance with Always On, HTTP/2, HTTPS and health checks, plus workspace-based Application Insights and Log Analytics. Keeping one instance preserves the in-memory order store and subscriber registry.

The API flushes SSE events and sends heartbeat comments after 15 seconds of inactivity. The mobile client reconnects after interruptions and receives the latest snapshot. Azure's Linux App Service has an approximately 240-second idle request limit, so streaming behavior must be verified through the actual hosting path. See [App Service request timeouts](https://learn.microsoft.com/en-gb/troubleshoot/azure/app-service/web-request-times-out-app-service).

The .NET 11 runtime setting is parameterized and its availability must be confirmed before provisioning. Automatic Azure deployment is disabled.
