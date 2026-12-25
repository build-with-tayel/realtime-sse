# Real-time from server to client: Server-Sent Events

This educational demo tracks an order through `Placed → Preparing → OnTheWay → Delivered` using Server-Sent Events (SSE).

The client opens an HTTP event stream and the server sends order updates over that connection as they happen. The client continues to use ordinary HTTP requests to create orders.

This is the third implementation in the series. It uses the same .NET 11 order domain and will use an Expo mobile client so the communication techniques can be compared directly.
