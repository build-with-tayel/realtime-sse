# Real-time from server to client: Server-Sent Events

This educational demo tracks an order through `Placed → Preparing → OnTheWay → Delivered` using Server-Sent Events (SSE).

The client opens an HTTP event stream and the server sends order updates over that connection as they happen. The client continues to use ordinary HTTP requests to create orders.

This is the third implementation in the series. It uses the same .NET 11 order domain and Expo mobile client so the communication techniques can be compared directly.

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

| Benefit or cost | What it means in this demo |
|---|---|
| One-way server push | Order updates arrive over an ordinary HTTP response. Creating and advancing orders still use HTTP requests. |
| Low latency | An active stream delivers a new snapshot as soon as the server publishes it, subject to network and processing latency. |
| Fewer requests | One active order maintains one stream rather than sending two-second short polls or reopening a long poll after every response. |
| Open connections | 1,000 active tracked orders can keep about 1,000 server requests open. Ports, memory and hosting limits matter. |
| Heartbeats | An idle stream emits about four comment frames per minute at the 15-second interval. They keep traffic flowing without triggering UI updates. |
| Buffering | A proxy can hold response chunks and delay updates. The API disables buffering where supported and flushes each frame. The full hosting path still needs testing. |
| Reconnection | The mobile client uses the 3-second retry hint with capped backoff. It receives the latest snapshot after reconnecting; intermediate versions missed while offline are not replayed. |
| Cleanup and state | Delivery or screen unmount cancels the mobile subscription, and server cancellation removes the subscriber. In-memory order state requires a single instance for this demo. |

Compared with long polling, SSE keeps a single response open across multiple updates. It works well for a one-way feed, while bidirectional communication and a durable event history need additional design.

The decision is recorded in [ADR 001](docs/adr-001-use-sse.md).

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
