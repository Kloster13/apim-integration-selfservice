# APIM Integration Self-service

A self-service portal where a partner orders an integration to Arla's APIs. The partner answers a question flow, and the portal then sets up the access automatically: an APIM subscription, Entra ID access and the partner's configuration in Key Vault. The partner follows the order's status in the portal. Today only the 3PL integration type can be ordered.

## Parts of the solution

| Part | Folder | Purpose |
|---|---|---|
| Portal frontend | `src/portal-frontend` | React and Vite. Question flow, ordering and status overview |
| Portal backend | `src/PortalBackend` | ASP.NET Core Web API. Flow, orders, step orchestration, timeout and resend. Postgres database |
| Messaging | `src/Messaging` | Shared messages, Service Bus publisher and error codes |
| apim-service | `src/apim-service` | Worker. Creates the APIM subscription and saves its key in Key Vault |
| entra-id-service | `src/entra-id-service` | Worker. Simulates creating Entra ID access |
| key-vault-service | `src/key-vault-service` | Worker. Creates or tags the partner's secret in Key Vault |
| notification-service | `src/notification-service` | Worker. Writes a message to the console when an order has completed or failed |

`PortalBackend` is split into `PortalWebApi` (controllers and background services), `Services`, `Contracts` (interfaces and exceptions), `Entities` and `DatabaseRepositories` (EF Core and seed data).

## How it fits together

1. The frontend fetches questions from the API, and the backend validates the answers step by step.
2. When the flow is complete, the backend saves the order with three steps and sends the first command on Service Bus.
3. The workers each perform one step, in the order apim, Entra ID, Key Vault. They report back to the portal, which sends the next command.
4. When the last step is done, or a step fails, the portal sends `OrderCompleted` or `OrderFailed`, and notification-service reacts.

The order's steps and status are shown in the frontend. An order that hangs is failed automatically after 15 minutes. An order that was not started because Service Bus was down is sent again.

Details:

- [API specification](docs/api-specification.md)
- [Message specification](docs/message-specification.md)
- [Test overview](docs/testing.md)
- [User stories](docs/userstories.md)

## Run locally

Prerequisites: .NET SDK, Node.js, Docker, a local Postgres and the Azure CLI (the workers use `az login` for Azure in development).

**1. Service Bus emulator**

```powershell
docker compose up -d
```

The emulator listens on port 5672 and creates the topic and subscriptions from `servicebus-config.json`.

**2. Database**

The portal's `appsettings.Development.json` expects Postgres on `localhost:5432` with the database `apim_selfservice`. When started in Development, migrations and seed data run automatically.

**3. Portal backend** (http://localhost:5290)

```powershell
dotnet run --project src/PortalBackend/PortalWebApi
```

**4. Workers**

```powershell
dotnet run --project src/apim-service/apim-service-worker
dotnet run --project src/entra-id-service/entra-id-worker
dotnet run --project src/key-vault-service/key-vault-service-worker
dotnet run --project src/notification-service/notification-service-worker
```

**5. Frontend**

```powershell
cd src/portal-frontend
npm install
npm run dev
```

Vite forwards `/api` to `http://localhost:5290`.

## Configuration

| Setting | Where | Description |
|---|---|---|
| `ConnectionStrings:Default` | Portal | Postgres |
| `ServiceBus:ConnectionString` and `ServiceBus:Topics` | Portal and all workers | Service Bus and subscription names |
| `StepTimeout` | Portal | How long a step may go without an answer (15 min) and how often to check |
| `DispatchRetry` | Portal | How old an unstarted order must be (1 min) before its first command is sent again |
| `Apim:Environments:{environment}` | apim-service | `AzureSubscriptionId`, `ServiceName`, `ResourceGroupName`, `VaultURI` and `Products:{integration}` |
| `KeyVault:Environments:{environment}` | key-vault-service | `VaultURI` and `SystemID` |
| `Apim:MaxDeliveryCount`, `KeyVault:MaxDeliveryCount` | Workers | Must match the subscription's `MaxDeliveryCount` (5) |

The environment names are `DEV`, `QA`, `PROD` and `SB` (sandbox). Today only sandbox is offered as a choice in the flow.

## Tests

```powershell
dotnet test
```

```powershell
cd src/portal-frontend
npm test
```

The integration tests in the portal backend need a local Postgres. See the [test overview](docs/testing.md).
