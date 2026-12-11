# API Specification

The HTTP API between the portal frontend and `PortalWebApi`. All paths are under `/api`. Requests and responses are JSON with camelCase names.

Locally the API runs on `http://localhost:5290`. The frontend's Vite server forwards `/api` to it.

| Method | Path | Description |
|---|---|---|
| GET | `/api/integrations` | Integration types that can be ordered |
| GET | `/api/integrations/{integrationId}` | The integration type with its start question |
| POST | `/api/integrations/next` | Validates answers and returns the next question |
| POST | `/api/orders` | Creates an order |
| GET | `/api/orders?requestedBy={mail}` | A user's orders with status |

## Error format

All errors are returned as JSON.

```json
{ "error": "Description of the error", "questionId": "guid, or omitted" }
```

`questionId` is only present when the error is about the answer to one specific question.

| Status | Cause |
|---|---|
| 400 | Invalid input (`RequestedBy` missing, answers that do not fit the flow, invalid URL, no environment chosen, partner name over 200 characters) |
| 404 | Integration type or order not found |
| 422 | The integration type cannot be ordered yet |
| 500 | Internal error. Unknown errors return the text `An unexpected error occurred` |

## Shared types

### QuestionAnswerDto

One answer. A choice question uses `answerId`, a text question uses `answerValue`.

| Field | Type | Description |
|---|---|---|
| `questionId` | guid | The question being answered |
| `answerId` | guid or null | The chosen answer option. A multiple choice question has one answer per chosen option |
| `answerValue` | string or null | The text of a text question |

### QuestionDto

| Field | Type | Description |
|---|---|---|
| `id` | guid | |
| `order` | int | Position in the flow |
| `text` | string | The question |
| `questionType` | int | `0` TextInput, `1` SingleChoice, `2` MultipleChoice |
| `textFormat` | int | `0` None, `1` Url. Only used for TextInput |
| `isRequired` | bool | |
| `isStart` | bool | The first question of the flow |
| `options` | AnswerOptionDto[] | `id`, `label`, `value` |

## GET /api/integrations

Returns the integration types that can be ordered.

```json
[ { "id": "guid", "name": "3PL", "description": "..." } ]
```

## GET /api/integrations/{integrationId}

Returns the integration type with only its start question. 404 if the type does not exist.

```json
{
  "id": "guid", "name": "3PL", "description": "...",
  "questions": [ /* QuestionDto, the start question only */ ]
}
```

## POST /api/integrations/next

Validates the answers so far and returns the next unanswered question. The flow follows the transitions given by the answers.

Request:

```json
{
  "integrationId": "guid",
  "requestedBy": "user@example.com",
  "answers": [ { "questionId": "guid", "answerId": null, "answerValue": "Acme Logistics" } ]
}
```

Response:

```json
{
  "nextQuestion": { /* QuestionDto, null when the flow is complete */ },
  "answers": [ /* the validated answers */ ],
  "isComplete": false
}
```

Returns 400 with `questionId` if an answer is invalid, belongs to a question outside the path, or the flow contains a cycle. Text answers are trimmed. URL questions require `https://`.

## POST /api/orders

Creates an order. The flow must be complete and `requestedBy` is required. The order is saved with three steps (apim, entra-id, key-vault) and the first command is sent on Service Bus. If Service Bus fails, the user still gets the order id and a background service sends the command again (see the [message specification](message-specification.md)).

Request: the same fields as `/api/integrations/next`.

Response:

```json
{ "orderId": "guid" }
```

Returns 422 if the integration type cannot be ordered.

## GET /api/orders?requestedBy={mail}

Returns the user's orders, newest first. `requestedBy` is required (400 if missing).

```json
[
  {
    "id": "guid",
    "integrationName": "3PL",
    "requestedBy": "user@example.com",
    "partnerName": "Acme Logistics",
    "createdAt": "2026-01-01T12:00:00+00:00",
    "status": "InProgress",
    "steps": [
      {
        "id": "guid", "stepOrder": 1, "serviceName": "apim-service",
        "displayName": "API access", "description": "...",
        "status": "Completed", "errorUserMessage": null
      }
    ],
    "results": [
      { "environment": "Sandbox", "items": [ { "label": "Subscription", "value": "3PL-AcmeLogistics" } ] }
    ],
    "questionHistory": [ { "questionText": "What is the name of your company?", "answerText": "Acme Logistics" } ]
  }
]
```

| Field | Description |
|---|---|
| `status` | Status of the order and of a step: `Received`, `InProgress`, `Completed` or `Failed` |
| `steps[].errorUserMessage` | Prepared text for the partner. Only set on a failed step |
| `results` | Only filled on a completed order. Contains names and ids, never secrets |
| `questionHistory` | The questions and answers the order was created with |
