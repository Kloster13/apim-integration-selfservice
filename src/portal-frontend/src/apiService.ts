import type {
  ApiError,
  CreateOrderRequest,
  FlowState,
  IntegrationSummary,
  NextQuestionRequest,
  OrderConfirmation,
  OrderStatus,
} from "./types"

const BASE_URL = "/api"

// An error answer from the backend. questionId is set when the error is about the answer to one question.
export class ApiRequestError extends Error {
  readonly questionId: string | null

  constructor(message: string, questionId: string | null) {
    super(message)
    this.questionId = questionId
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${BASE_URL}${path}`, init)
  if (!res.ok) {
    const data: Partial<ApiError> = await res.json().catch(() => ({}))
    throw new ApiRequestError(data.error ?? "Something went wrong. Try again later.", data.questionId ?? null)
  }
  return res.json()
}

export function getListOfIntegrations(): Promise<IntegrationSummary[]> {
  return request("/integrations")
}

function post<T>(path: string, body: unknown): Promise<T> {
  return request(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  })
}

export function getNextQuestion(body: NextQuestionRequest): Promise<FlowState> {
  return post("/integrations/next", body)
}

export function createOrder(body: CreateOrderRequest): Promise<OrderConfirmation> {
  return post("/orders", body)
}

export function getOrderStatus(requestedBy: string): Promise<OrderStatus[]> {
  const query = new URLSearchParams({ requestedBy })
  return request(`/orders?${query}`)
}