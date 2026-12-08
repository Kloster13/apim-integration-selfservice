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

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${BASE_URL}${path}`, init)
  if (!res.ok) {
    const data: ApiError = await res.json()
    throw new Error(data.error)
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