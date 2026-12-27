# Real-time from server to client: Server-Sent Events

This educational demo tracks an order through `Placed → Preparing → OnTheWay → Delivered` using Server-Sent Events (SSE).

Server-Sent Events (SSE) is a standardized HTTP-based event stream using the `text/event-stream` media type. The client opens a long-lived HTTP response and the server sends UTF-8 events as updates become available. The stream carries data from server to client; the client uses ordinary HTTP requests to create and advance orders.

This is the third implementation in the series. It uses the same .NET 11 order domain and Expo mobile client so the communication techniques can be compared directly.

## Real-time series

Follow the same order-tracking demo across eight techniques.

- [01 · Short polling](https://github.com/build-with-tayel/realtime-short-polling/blob/dev/README.md)
- [02 · Long polling](https://github.com/build-with-tayel/realtime-long-polling/blob/dev/README.md)
- **03 · Server-Sent Events (current)**
- [04 · WebSockets](https://github.com/build-with-tayel/realtime-websockets/blob/dev/README.md)
- [05 · SignalR](https://github.com/build-with-tayel/realtime-signalr/blob/dev/README.md)
- [06 · Azure Web PubSub](https://github.com/build-with-tayel/realtime-managed-pubsub/blob/dev/README.md)
- [07 · gRPC streaming](https://github.com/build-with-tayel/realtime-gRPC/blob/dev/README.md)
- [08 · WebTransport](https://github.com/build-with-tayel/realtime-web-transport/blob/dev/README.md)

## How SSE works

The app creates an order with a normal HTTP POST and opens one event stream per active order. The server sends the current snapshot immediately, followed by each subsequent order update. An event ID identifies the version; the client applies only newer versions to the order card.

```mermaid
sequenceDiagram
    participant App as Expo mobile app
    participant API as .NET API
    participant Operator as Demo operator
    App->>API: POST /orders
    API-->>App: 201 Placed, version 0
    App->>API: GET /orders/id/stream
    API-->>App: 200 text/event-stream
    API-->>App: order-status, id 0
    Note over App,API: Stream stays open
    API-->>App: Heartbeat comment after 15 idle seconds
    Operator->>API: POST /orders/id/advance
    API-->>Operator: 200 Preparing, version 1
    API-->>App: order-status, id 1
    Note over App,API: Reconnect after an interruption
    App->>API: GET /orders/id/stream
    API-->>App: Current snapshot, id 1
    Operator->>API: Advance to OnTheWay and Delivered
    API-->>App: order-status, id 2 then id 3
    Note over App,API: Close stream at Delivered
```

An example event on the wire:

```text
id: 1
event: order-status
retry: 3000
data: {"id":"ORD-0001","status":"Preparing","updatedAt":"2026-12-25T12:01:00Z","version":1}

: heartbeat

```

A blank line terminates an event. The retry field suggests a 3-second reconnect delay. The heartbeat is a comment and does not change order status or version.

## Run the demo locally

### Prerequisites

- .NET SDK 11.0.101 or a compatible 11.0 patch
- Node.js 24 and npm
- Expo Go on a compatible device or simulator, or a local development build
- curl and jq for the HTTP smoke test

### 1. Start the backend

From the repository root:

```bash
dotnet run --project apps/backend/OrderTracker.csproj
```

Open [health](http://localhost:5063/health) and [Swagger](http://localhost:5063/swagger).

### 2. Configure and launch Expo

```bash
cd apps/mobile
cp .env.example .env.local
npm ci
```

Set `EXPO_PUBLIC_API_URL` in `.env.local` for your device:

| Client | API URL |
|---|---|
| iOS simulator | `http://localhost:5063` |
| Android emulator | `http://10.0.2.2:5063` |
| Physical device | `http://<computer-LAN-IP>:5063` |

For a physical device, start the backend with `dotnet run --project apps/backend/OrderTracker.csproj --urls http://0.0.0.0:5063` and use the same trusted local network.

```bash
npx expo start
```

Open the app in Expo Go or an installed simulator.

### 3. Track an order

1. Tap **Create order**. The card starts at Placed, version 0, with a Connected badge once the stream opens.
2. In Swagger, execute `POST /orders/{id}/advance` with the card's order ID.
3. Watch the status, version and progress bar update from the event stream.
4. Briefly interrupt the client network connection and restore it. The card shows Reconnecting, then Connected when the stream is restored. The current snapshot catches up with any changes made while disconnected.
5. Advance the order until Delivered. The badge shows Completed and the subscription closes.

### 4. Inspect raw SSE frames

Create a separate order in Swagger or from a terminal:

```bash
curl -fsS -X POST http://localhost:5063/orders
```

Use the returned ID in the following examples. Run the stream in a second terminal:

```bash
curl -N -H 'Accept: text/event-stream' http://localhost:5063/orders/ORD-0001/stream
```

Wait 15 seconds to see a heartbeat. Then execute the advance operation in Swagger or run:

```bash
curl -fsS -X POST http://localhost:5063/orders/ORD-0001/advance
```

The pending stream displays Preparing, version 1 immediately. Advance twice more to see the remaining events and terminal closure. Press Ctrl+C on an active stream to inspect subscriber cleanup in backend logs.

The automated smoke test performs this flow with bounded requests and checks event IDs, statuses, heartbeat and terminal closure:

```bash
bash scripts/smoke-api.sh http://localhost:5063 dev
```

### 5. Stop the demo

Press Ctrl+C in the Expo, curl and backend terminals.

## Trade-offs

### Pros

| Advantage | What it means |
|---|---|
| Near-real-time server push | The server sends a new snapshot on an active stream as soon as it publishes the update, subject to network and processing latency. |
| Reconnection support | Browser `EventSource` reconnects after interruptions and supports event IDs, a server-specified retry interval and the `Last-Event-ID` request header. The server can use that ID to resume from a stored event history. |
| Lower recurring request overhead | An open stream carries multiple updates on one HTTP response, reducing repeated request headers and empty polling responses. HTTP/2 and HTTP/3 can multiplex streams when supported by the client and hosting path. |
| Native browser API and readable framing | `EventSource` provides a small browser API for named events and UTF-8 data. JSON payloads, plain text and event IDs are straightforward to inspect using browser tools or curl. |
| Standard HTTP compatibility | SSE uses HTTP/HTTPS without a WebSocket upgrade. It can integrate into existing HTTP infrastructure that supports long-lived streaming responses. |

The Expo demo uses `expo/fetch` to read and parse the stream, with a three-second retry hint and capped reconnect backoff. A reconnection returns the current snapshot and version. Durable replay of intermediate events would require server-side event history.

References: [WHATWG Server-Sent Events](https://html.spec.whatwg.org/multipage/server-sent-events.html) and [MDN SSE guide](https://developer.mozilla.org/en-US/docs/Web/API/Server-sent_events/Using_server-sent_events).

### Cons

| Disadvantage | What it means |
|---|---|
| One-way communication | The event stream delivers server-to-client updates. Client commands use separate HTTP requests, such as the POST endpoints for creating and advancing orders. |
| Persistent connection resources | Each active order in this demo keeps a pending event stream and subscriber state. Large numbers of clients require connection capacity, memory, bounded buffering and fan-out resources. Hosting with short request limits may require frequent renewal. |
| HTTP/1.1 browser connection limits | Browsers commonly allow around six concurrent HTTP/1.1 connections per origin, shared across tabs. Multiple streams can consume that capacity and delay ordinary requests. HTTP/2 and HTTP/3 multiplexing improve this, subject to negotiated stream limits. |
| Text-only event format and authentication constraints | SSE carries UTF-8 text. Binary data needs an encoding such as Base64, which adds size. Native browser `EventSource` supports credential options and has no arbitrary request-header option; cookie authentication or a Fetch-based SSE client can support alternative authentication flows. |
| Intermediate buffering and timeouts | Proxies, CDNs and load balancers can buffer events or close idle responses. Streaming requires appropriate timeout and buffering configuration. The demo flushes each event and sends heartbeats; the full hosted path still needs verification. |

### Idle traffic versus connection resources

Compare one unchanged active order across the three demos. These rates are illustrative and exclude setup, update traffic and reconnects.

| Metric | Short polling (2 seconds) | Long polling (25 seconds) | SSE (15-second heartbeat) |
|---|---:|---:|---:|
| Recurring HTTP requests per minute | 30 | About 2.4 | 0 while the stream remains connected |
| Recurring HTTP requests per second for 1,000 active orders | 500 | About 40 | 0 while streams remain connected |
| Pending requests for 1,000 unchanged active orders | Brief, subject to request duration | About 1,000 | About 1,000 logical event streams |
| Update detection | Next poll | Pending request completes on change | Next event on the open stream |

Each idle SSE stream emits about four heartbeat comment frames per minute with the configured 15-second interval. These frames keep traffic flowing without changing the order version or triggering a UI update. Physical connection counts depend on the HTTP protocol and multiplexing.

Delivery or screen unmount cancels the mobile subscription, and server cancellation removes the subscriber. The demo keeps order state and subscriptions in memory; horizontal scaling requires shared order state and distributed notification.

### When to use SSE

- LLM token streaming and other incremental text responses.
- Live tickers, dashboards and activity feeds.
- CI/CD logs and background job progress.
- Notifications and order tracking where updates predominantly flow from server to client.

For frequent low-latency two-way interaction, such as multiplayer games or collaborative editing, consider [WebSockets](https://github.com/build-with-tayel/realtime-websockets/blob/dev/README.md).

## Infrastructure

The Bicep templates in `infra/` define separate dev, staging and prod environments. Each uses a single Linux B1 App Service instance with Always On, HTTP/2, HTTPS and health checks, plus workspace-based Application Insights and Log Analytics. Keeping one instance preserves the in-memory order store and subscriber registry.

The API flushes SSE events and sends heartbeat comments after 15 seconds of inactivity. The mobile client reconnects after interruptions and receives the latest snapshot. Azure's Linux App Service has an approximately 240-second idle request limit, so streaming behavior must be verified through the actual hosting path. See [App Service request timeouts](https://learn.microsoft.com/en-gb/troubleshoot/azure/app-service/web-request-times-out-app-service).

The .NET 11 runtime setting is parameterized and its availability must be confirmed before provisioning. Automatic Azure deployment is disabled.

### Preview staging infrastructure

From the repository root with an authenticated Azure CLI and the intended subscription selected:

```bash
az deployment sub what-if --location eastus2 --parameters infra/staging.bicepparam
```

This previews subscription-scoped changes. See [Bicep what-if](https://learn.microsoft.com/en-us/azure/azure-resource-manager/bicep/deploy-what-if).

## CI and deployment

Pull requests targeting `dev`, `staging` and `prod` validate Conventional Commit titles, descriptions and the promotion path `feature → dev → staging → prod`. CI also checks backend formatting, builds, tests, the live SSE smoke flow, NuGet advisories, mobile lint, TypeScript, Expo Doctor, iOS and Android bundle exports, npm advisories and Bicep compilation.

The reusable deployment workflow builds and publishes the backend, previews and provisions Azure infrastructure, deploys the API and runs the same SSE smoke test. The dev, staging and prod caller files have the `.yml.disabled` suffix.

To configure Azure OIDC for a future deployment:

1. Create GitHub environments named `dev`, `staging` and `prod`, with appropriate branch restrictions.
2. Create a Microsoft Entra application or user-assigned managed identity with a federated credential for each environment. Use issuer `https://token.actions.githubusercontent.com`, audience `api://AzureADTokenExchange` and subject `repo:build-with-tayel/realtime-sse:environment:<environment>`.
3. Grant the identity the Azure role permissions required for subscription-scoped infrastructure and App Service publishing.
4. Set the GitHub environment variables `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`.
5. After verifying Azure access, set the repository variable `ENABLE_AZURE_DEPLOYMENT` to `true` and rename the intended environment caller to `.yml`.

See [Azure OIDC authentication](https://learn.microsoft.com/en-us/azure/developer/github/connect-from-azure-openid-connect) for the federation and role assignment steps.
