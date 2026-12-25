# Real-time from server to client: Server-Sent Events

This educational demo tracks an order through `Placed → Preparing → OnTheWay → Delivered` using Server-Sent Events (SSE).

The client opens an HTTP event stream and the server sends order updates over that connection as they happen. The client continues to use ordinary HTTP requests to create orders.

This is the third implementation in the series. It uses the same .NET 11 order domain and Expo mobile client so the communication techniques can be compared directly.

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

Pull requests targeting `dev`, `staging` and `prod` validate Conventional Commit titles, descriptions and the promotion path `feature → dev → staging → prod`. CI also checks backend formatting, builds, tests, NuGet advisories, mobile lint, TypeScript, Expo Doctor, iOS and Android bundle exports, npm advisories and Bicep compilation.

The reusable deployment workflow builds and publishes the backend, previews and provisions Azure infrastructure, deploys the API and checks its health. The dev, staging and prod caller files have the `.yml.disabled` suffix.

To configure Azure OIDC for a future deployment:

1. Create GitHub environments named `dev`, `staging` and `prod`, with appropriate branch restrictions.
2. Create a Microsoft Entra application or user-assigned managed identity with a federated credential for each environment. Use issuer `https://token.actions.githubusercontent.com`, audience `api://AzureADTokenExchange` and subject `repo:build-with-tayel/realtime-sse:environment:<environment>`.
3. Grant the identity the Azure role permissions required for subscription-scoped infrastructure and App Service publishing.
4. Set the GitHub environment variables `AZURE_CLIENT_ID`, `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID`.
5. After verifying Azure access, set the repository variable `ENABLE_AZURE_DEPLOYMENT` to `true` and rename the intended environment caller to `.yml`.

See [Azure OIDC authentication](https://learn.microsoft.com/en-us/azure/developer/github/connect-from-azure-openid-connect) for the federation and role assignment steps.
