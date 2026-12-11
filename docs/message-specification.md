# Message Specification

The portal and the workers communicate over Azure Service Bus. All messages are sent on one topic, `sbt-selfservice`. Each receiver has its own subscription with a correlation filter on the application property `EventType`.

The setup for the local emulator is in `servicebus-config.json`.

## Overview

```
Portal ──CreateSubscription──────────▶ apim-service
apim-service ──StepCompleted/Failed──▶ Portal
Portal ──CreateEntraIdAccess─────────▶ entra-id-service
entra-id-service ──StepCompleted─────▶ Portal
Portal ──RegisterPartnerTags─────────▶ key-vault-service
key-vault-service ──StepCompleted/Failed─▶ Portal
Portal ──OrderCompleted / OrderFailed─▶ notification-service
```

The portal controls the order of the steps. A worker only answers for its own step, and the portal sends the next command once it has saved the answer.

## Subscriptions

| Subscription | Listener | EventType |
|---|---|---|
| `sbts-apim-service` | apim-service | `CreateSubscription` |
| `sbts-entra-id-service` | entra-id-service | `CreateEntraIdAccess` |
| `sbts-key-vault-service` | key-vault-service | `RegisterPartnerTags` |
| `sbts-portal-service` | Portal | `StepCompleted`, `StepFailed` |
| `sbts-notification-service` | notification-service | `OrderCompleted`, `OrderFailed` |

All subscriptions have `MaxDeliveryCount` 5, a 2-minute lock and dead-lettering on expiry. Messages live for at most 1 hour.

## Common rules

- The body is JSON (`application/json`). Workers use camelCase in `Result`.
- The application property `EventType` selects the subscription.
- `MessageId` is `{orderId}-{EventType}`, except for `StepCompleted` and `StepFailed`, where the worker uses a random id.
- All consumers use `MaxConcurrentCalls = 1` and complete the message manually.
- A message with an unknown `EventType` or a body that cannot be read is dead-lettered.
- Environment names (`ApimEnvironmentName`) are sent as text: `DEV`, `QA`, `PROD`, `SB`.

## Commands from the portal

### CreateSubscription

Sent when the order is created, and again by `OrderDispatchRetryService` if the first attempt failed.

| Field | Type | Description |
|---|---|---|
| `orderId` | guid | |
| `integrationName` | string | For example `3PL` |
| `partnerName` | string | The partner's name from the answer |
| `environments` | string[] | The chosen environments |
| `requestedBy` | string | The user's mail |
| `orderCreatedAt` | datetime | When the order was created. Used to recognise a subscription the order itself created on an earlier delivery |

### CreateEntraIdAccess

Sent when the APIM step has completed.

| Field | Type |
|---|---|
| `orderId` | guid |
| `integrationName` | string |
| `requestedBy` | string |

### RegisterPartnerTags

Sent when the Entra ID step has completed. `apimSubscriptionName` and the environments come from the stored result of the APIM step.

| Field | Type | Description |
|---|---|---|
| `orderId` | guid | |
| `requestedBy` | string | |
| `environments` | string[] | Environments from the APIM result |
| `apimSubscriptionName` | string | Becomes the name of the partner's secret |
| `partnerId` | string | SAP plant number, for example `W381_3PL` |
| `tags` | `{key, value}[]` | Tags for the secret, built from the answers |
| `orderCreatedAt` | datetime | As above |

## Replies from the workers

### StepCompleted and StepFailed (OrderStepUpdated)

Both have the same body. `EventType` tells whether the step succeeded.

| Field | Type | Description |
|---|---|---|
| `orderId` | guid | |
| `requestedBy` | string | |
| `serviceName` | string | `apim-service`, `entra-id-service` or `key-vault-service` |
| `succeeded` | bool | |
| `result` | object or null | A JSON object (not a string), stored unchanged on the step. See below |
| `errorCode` | string or null | Only on failure |
| `userMessage` | string or null | Prepared text for the partner. Only on failure |

Error codes: `CONFIG_MISSING`, `ALREADY_EXISTS`, `INVALID_PARTNER_NAME`, `TEMPORARY_FAILURE`, `TIMEOUT`, `UNEXPECTED`. Technical error text is never sent to the portal. It stays in the worker's log.

#### Result per worker

apim-service:

```json
{ "results": [ { "environment": "SB", "apimSubscriptionName": "3PL-AcmeLogistics", "displayName": "...", "apiProduct": "..." } ] }
```

entra-id-service:

```json
{ "result": "Simulated success" }
```

key-vault-service:

```json
{ "results": [ { "environment": "SB", "keyName": "3PL-AcmeLogistics", "tagsSet": [ { "key": "PartnerID", "value": "W381_3PL" } ] } ] }
```

Results never contain keys or secrets.

## Events from the portal

### OrderCompleted

Sent when the last step has completed.

| Field | Type |
|---|---|
| `orderId` | guid |
| `requestedBy` | string |
| `integrationName` | string |

### OrderFailed

Sent when a step fails, or when `StepTimeoutWatchdog` fails an order.

| Field | Type | Description |
|---|---|---|
| `orderId` | guid | |
| `requestedBy` | string | |
| `serviceName` | string | The step that failed |
| `errorCode` | string | Fixed code, see above |
| `userMessage` | string | Text that can be shown to the partner |

## Errors and redelivery

| Situation | Handling |
|---|---|
| Temporary failure in a worker, and the delivery is not the last one | The message is abandoned and delivered again. Anything already created is rolled back |
| Temporary failure on the last delivery, or a permanent failure | The worker sends `StepFailed` with an error code and text |
| Message with unknown `EventType` or invalid body | Dead-lettered |
| The same step update is delivered twice | The portal gives the same outcome again, so a missing follow-up message can be sent. An old duplicate is ignored |
| A reply that does not fit the order's state | Ignored |
| The first command was never sent (for example Service Bus was down) | `OrderDispatchRetryService` sends `CreateSubscription` again for orders still `Received` after 1 minute |
| A step does not answer | `StepTimeoutWatchdog` fails the order after 15 minutes and sends `OrderFailed` with the code `TIMEOUT` |
| A worker and the portal change the order at the same time | Status is a concurrency token. The worker's reply wins over the timeout |

The time limits are in the portal's `appsettings.json` under `StepTimeout` and `DispatchRetry`. `MaxDeliveryCount` in the workers' settings must match the subscription's.
