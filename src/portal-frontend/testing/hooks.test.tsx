/// <reference types="vitest/globals" />
import {renderHook, act, waitFor} from "@testing-library/react"
import * as apiService from "../src/apiService"
import {ApiRequestError} from "../src/apiService"
import {CURRENT_USER} from "../src/currentUser"
import {useIntegrations} from "../src/hooks/useIntegrations"
import {useOrderStatus} from "../src/hooks/useOrderStatus"
import {useQuestionFlow} from "../src/hooks/useQuestionFlow"
import {QuestionType, TextFormat} from "../src/types"
import type {FlowState, IntegrationSummary, OrderConfirmation, OrderStatus, Question} from "../src/types"

// ApiRequestError stays real: useQuestionFlow tells field errors apart with instanceof
vi.mock("../src/apiService", async (importOriginal) => ({
  ...(await importOriginal<typeof import("../src/apiService")>()),
  getListOfIntegrations: vi.fn(),
  getNextQuestion: vi.fn(),
  createOrder: vi.fn(),
  getOrderStatus: vi.fn(),
}))

const mockApiService = vi.mocked(apiService)

const mockIntegration: IntegrationSummary = {
  id: "type-1",
  name: "3PL",
  description: "Onboard a 3PL partner",
}

const mockTextQuestion: Question = {
  id: "q-name",
  order: 1,
  text: "What is the name of your company?",
  questionType: QuestionType.TextInput,
  textFormat: TextFormat.None,
  isRequired: true,
  isStart: true,
  options: [],
}

const mockChoiceQuestion: Question = {
  id: "q-env",
  order: 2,
  text: "Which environments should be set up?",
  questionType: QuestionType.MultipleChoice,
  textFormat: TextFormat.None,
  isRequired: true,
  isStart: false,
  options: [
    {id: "opt-sandbox", label: "Sandbox", value: "sandbox"},
    {id: "opt-dev", label: "Development", value: "dev"},
  ],
}

const mockNewQuestion: Question = {
  ...mockTextQuestion,
  id: "q-url",
  order: 3,
  text: "What is your endpoint?",
  isStart: false,
  textFormat: TextFormat.Url,
}

const next = (question: Question): FlowState => ({nextQuestion: question, answers: [], isComplete: false})
const complete: FlowState = {nextQuestion: null, answers: [], isComplete: true}

const mockConfirmation: OrderConfirmation = {orderId: "order-1"}

const mockOrder = (status: string): OrderStatus => ({
  id: "order-1",
  integrationName: "3PL",
  requestedBy: CURRENT_USER,
  partnerName: "Test Company",
  createdAt: "2026-12-01T10:00:00Z",
  status,
  steps: [],
  results: [],
})

beforeEach(() => {
  vi.clearAllMocks()
})

afterEach(() => {
  vi.useRealTimers()
})

describe("useIntegrations", () => {
  test("fetches integrations on mount", async () => {
    mockApiService.getListOfIntegrations.mockResolvedValue([mockIntegration])

    const {result} = renderHook(() => useIntegrations())

    await waitFor(() => {
      expect(result.current.integrations).toEqual([mockIntegration])
    })
    expect(result.current.error).toBeNull()
  })

  test("integrations is empty before the answer arrives", () => {
    mockApiService.getListOfIntegrations.mockReturnValue(new Promise(() => {}))

    const {result} = renderHook(() => useIntegrations())

    expect(result.current.integrations).toEqual([])
  })

  test("sets error when getListOfIntegrations throws", async () => {
    mockApiService.getListOfIntegrations.mockRejectedValue(new Error("Load failed"))

    const {result} = renderHook(() => useIntegrations())

    await waitFor(() => {
      expect(result.current.error).toBe("Load failed")
    })
  })
})

describe("useOrderStatus", () => {
  // Lets the resolved api promise and the state update it causes run
  const flush = () => act(async () => {})

  test("fetches orders for requestedBy on mount", async () => {
    mockApiService.getOrderStatus.mockResolvedValue([mockOrder("Completed")])

    const {result} = renderHook(() => useOrderStatus(CURRENT_USER))

    await waitFor(() => {
      expect(result.current.orders).toHaveLength(1)
    })
    expect(mockApiService.getOrderStatus).toHaveBeenCalledWith(CURRENT_USER)
  })

  test("does not fetch when requestedBy is empty", () => {
    const {result} = renderHook(() => useOrderStatus(""))

    expect(result.current.orders).toEqual([])
    expect(mockApiService.getOrderStatus).not.toHaveBeenCalled()
  })

  test("sets error when getOrderStatus throws", async () => {
    mockApiService.getOrderStatus.mockRejectedValue(new Error("Load failed"))

    const {result} = renderHook(() => useOrderStatus(CURRENT_USER))

    await waitFor(() => {
      expect(result.current.error).toBe("Load failed")
    })
  })

  test("reload fetches again and clears the error", async () => {
    mockApiService.getOrderStatus.mockRejectedValueOnce(new Error("Load failed"))
    mockApiService.getOrderStatus.mockResolvedValueOnce([mockOrder("Completed")])

    const {result} = renderHook(() => useOrderStatus(CURRENT_USER))
    await waitFor(() => expect(result.current.error).toBe("Load failed"))

    act(() => {
      result.current.reload()
    })

    await waitFor(() => {
      expect(result.current.orders).toHaveLength(1)
    })
    expect(result.current.error).toBeNull()
    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(2)
  })

  test("polls every 3 seconds while an order is in progress", async () => {
    vi.useFakeTimers()
    mockApiService.getOrderStatus.mockResolvedValue([mockOrder("InProgress")])

    renderHook(() => useOrderStatus(CURRENT_USER))
    await flush()
    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(1)

    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000)
    })
    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(2)

    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000)
    })
    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(3)
  })

  test("polls while an order is received", async () => {
    vi.useFakeTimers()
    mockApiService.getOrderStatus.mockResolvedValue([mockOrder("Received")])

    renderHook(() => useOrderStatus(CURRENT_USER))
    await flush()

    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000)
    })

    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(2)
  })

  test("does not poll when every order has ended", async () => {
    vi.useFakeTimers()
    mockApiService.getOrderStatus.mockResolvedValue([mockOrder("Completed"), {...mockOrder("Failed"), id: "order-2"}])

    renderHook(() => useOrderStatus(CURRENT_USER))
    await flush()

    await act(async () => {
      await vi.advanceTimersByTimeAsync(10000)
    })

    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(1)
  })

  test("stops polling when the active order has ended", async () => {
    vi.useFakeTimers()
    mockApiService.getOrderStatus.mockResolvedValueOnce([mockOrder("InProgress")])
    mockApiService.getOrderStatus.mockResolvedValue([mockOrder("Completed")])

    const {result} = renderHook(() => useOrderStatus(CURRENT_USER))
    await flush()

    await act(async () => {
      await vi.advanceTimersByTimeAsync(3000)
    })
    expect(result.current.orders[0].status).toBe("Completed")

    await act(async () => {
      await vi.advanceTimersByTimeAsync(10000)
    })
    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(2)
  })

  test("stops polling on unmount", async () => {
    vi.useFakeTimers()
    mockApiService.getOrderStatus.mockResolvedValue([mockOrder("InProgress")])

    const {unmount} = renderHook(() => useOrderStatus(CURRENT_USER))
    await flush()
    unmount()

    await act(async () => {
      await vi.advanceTimersByTimeAsync(10000)
    })

    expect(mockApiService.getOrderStatus).toHaveBeenCalledTimes(1)
  })
})

describe("useQuestionFlow", () => {
  // Starts the flow and answers the text question and the choice question. The flow is then complete.
  async function renderAnsweredFlow(onOrderCreated = vi.fn()) {
    mockApiService.getNextQuestion
      .mockResolvedValueOnce(next(mockTextQuestion))
      .mockResolvedValueOnce(next(mockChoiceQuestion))
      .mockResolvedValueOnce(complete)

    const hook = renderHook(() => useQuestionFlow(onOrderCreated))

    await act(async () => {
      hook.result.current.start("type-1")
    })
    await waitFor(() => expect(hook.result.current.currentQuestion?.id).toBe(mockTextQuestion.id))

    await act(async () => {
      hook.result.current.submit({text: "Test Company", picked: []})
    })
    await waitFor(() => expect(hook.result.current.currentQuestion?.id).toBe(mockChoiceQuestion.id))

    await act(async () => {
      hook.result.current.submit({text: "", picked: ["opt-sandbox", "opt-dev"]})
    })
    await waitFor(() => expect(hook.result.current.isComplete).toBe(true))

    vi.clearAllMocks()
    return hook
  }

  test("start fetches the first question with no answers", async () => {
    mockApiService.getNextQuestion.mockResolvedValue(next(mockTextQuestion))

    const {result} = renderHook(() => useQuestionFlow(vi.fn()))

    await act(async () => {
      result.current.start("type-1")
    })

    await waitFor(() => {
      expect(result.current.currentQuestion).toEqual(mockTextQuestion)
    })
    expect(result.current.integrationId).toBe("type-1")
    expect(mockApiService.getNextQuestion).toHaveBeenCalledWith({
      integrationId: "type-1",
      requestedBy: CURRENT_USER,
      answers: [],
    })
  })

  test("submit sends a text answer as answerValue and adds it to history", async () => {
    mockApiService.getNextQuestion
      .mockResolvedValueOnce(next(mockTextQuestion))
      .mockResolvedValueOnce(next(mockChoiceQuestion))

    const {result} = renderHook(() => useQuestionFlow(vi.fn()))
    await act(async () => {
      result.current.start("type-1")
    })
    await waitFor(() => expect(result.current.currentQuestion?.id).toBe(mockTextQuestion.id))

    await act(async () => {
      result.current.submit({text: "Test Company", picked: []})
    })

    await waitFor(() => {
      expect(result.current.currentQuestion?.id).toBe(mockChoiceQuestion.id)
    })
    expect(mockApiService.getNextQuestion).toHaveBeenLastCalledWith({
      integrationId: "type-1",
      requestedBy: CURRENT_USER,
      answers: [{questionId: "q-name", answerId: null, answerValue: "Test Company"}],
    })
    expect(result.current.history).toHaveLength(1)
    expect(result.current.history[0].value).toBe("Test Company")
  })

  test("submit sends one answer per picked option and joins their labels", async () => {
    const {result} = await renderAnsweredFlow()

    const choice = result.current.history[1]
    expect(choice.answers).toEqual([
      {questionId: "q-env", answerId: "opt-sandbox", answerValue: null},
      {questionId: "q-env", answerId: "opt-dev", answerValue: null},
    ])
    expect(choice.value).toBe("Sandbox, Development")
  })

  test("submit does nothing without a current question", async () => {
    const {result} = await renderAnsweredFlow()

    await act(async () => {
      result.current.submit({text: "Extra", picked: []})
    })

    expect(mockApiService.getNextQuestion).not.toHaveBeenCalled()
    expect(result.current.history).toHaveLength(2)
  })

  test("isComplete is true when the flow has no next question", async () => {
    const {result} = await renderAnsweredFlow()

    expect(result.current.isComplete).toBe(true)
    expect(result.current.currentQuestion).toBeNull()
  })

  test("sets error when getNextQuestion throws", async () => {
    mockApiService.getNextQuestion.mockRejectedValue(new Error("Load failed"))

    const {result} = renderHook(() => useQuestionFlow(vi.fn()))
    await act(async () => {
      result.current.start("type-1")
    })

    await waitFor(() => {
      expect(result.current.error).toBe("Load failed")
    })
    expect(result.current.fieldError).toBeNull()
  })

  test("sets fieldError when the error is about one question", async () => {
    mockApiService.getNextQuestion
      .mockResolvedValueOnce(next(mockTextQuestion))
      .mockRejectedValueOnce(new ApiRequestError("Name is too long", "q-name"))

    const {result} = renderHook(() => useQuestionFlow(vi.fn()))
    await act(async () => {
      result.current.start("type-1")
    })
    await waitFor(() => expect(result.current.currentQuestion?.id).toBe(mockTextQuestion.id))

    await act(async () => {
      result.current.submit({text: "x".repeat(300), picked: []})
    })

    await waitFor(() => {
      expect(result.current.fieldError).toEqual({questionId: "q-name", message: "Name is too long"})
    })
    expect(result.current.error).toBeNull()
    expect(result.current.history).toHaveLength(0)
  })

  test("a successful call clears earlier errors", async () => {
    mockApiService.getNextQuestion
      .mockRejectedValueOnce(new Error("Load failed"))
      .mockResolvedValueOnce(next(mockTextQuestion))

    const {result} = renderHook(() => useQuestionFlow(vi.fn()))
    await act(async () => {
      result.current.start("type-1")
    })
    await waitFor(() => expect(result.current.error).toBe("Load failed"))

    await act(async () => {
      result.current.start("type-1")
    })

    await waitFor(() => {
      expect(result.current.error).toBeNull()
    })
    expect(result.current.currentQuestion?.id).toBe(mockTextQuestion.id)
  })

  test("startEdit hides the current question and cancelEdit shows it again", async () => {
    const {result} = await renderAnsweredFlow()

    act(() => {
      result.current.startEdit(0)
    })
    expect(result.current.editingIndex).toBe(0)
    expect(result.current.isComplete).toBe(false)
    expect(result.current.currentQuestion).toBeNull()

    act(() => {
      result.current.cancelEdit()
    })
    expect(result.current.editingIndex).toBeNull()
    expect(result.current.isComplete).toBe(true)
  })

  test("saveEdit reuses earlier answers while the same questions are asked", async () => {
    const {result} = await renderAnsweredFlow()
    mockApiService.getNextQuestion
      .mockResolvedValueOnce(next(mockChoiceQuestion))
      .mockResolvedValueOnce(complete)

    act(() => {
      result.current.startEdit(0)
    })
    await act(async () => {
      await result.current.saveEdit(0, {text: "New Company", picked: []})
    })

    expect(mockApiService.getNextQuestion).toHaveBeenCalledTimes(2)
    expect(mockApiService.getNextQuestion).toHaveBeenLastCalledWith({
      integrationId: "type-1",
      requestedBy: CURRENT_USER,
      answers: [
        {questionId: "q-name", answerId: null, answerValue: "New Company"},
        {questionId: "q-env", answerId: "opt-sandbox", answerValue: null},
        {questionId: "q-env", answerId: "opt-dev", answerValue: null},
      ],
    })
    expect(result.current.history.map((step) => step.value)).toEqual(["New Company", "Sandbox, Development"])
    expect(result.current.editingIndex).toBeNull()
    expect(result.current.isComplete).toBe(true)
  })

  test("saveEdit stops at a question that was not answered before", async () => {
    const {result} = await renderAnsweredFlow()
    mockApiService.getNextQuestion.mockResolvedValueOnce(next(mockNewQuestion))

    act(() => {
      result.current.startEdit(1)
    })
    await act(async () => {
      await result.current.saveEdit(1, {text: "", picked: ["opt-sandbox"]})
    })

    expect(mockApiService.getNextQuestion).toHaveBeenCalledTimes(1)
    expect(result.current.history.map((step) => step.value)).toEqual(["Test Company", "Sandbox"])
    expect(result.current.currentQuestion?.id).toBe(mockNewQuestion.id)
    expect(result.current.isComplete).toBe(false)
  })

  test("saveEdit keeps history and stays in edit mode when it fails", async () => {
    const {result} = await renderAnsweredFlow()
    mockApiService.getNextQuestion.mockRejectedValueOnce(new ApiRequestError("Invalid name", "q-name"))

    act(() => {
      result.current.startEdit(0)
    })
    await act(async () => {
      await result.current.saveEdit(0, {text: "Bad", picked: []})
    })

    expect(result.current.fieldError).toEqual({questionId: "q-name", message: "Invalid name"})
    expect(result.current.editingIndex).toBe(0)
    expect(result.current.history[0].value).toBe("Test Company")
  })

  test("reset clears the flow", async () => {
    const {result} = await renderAnsweredFlow()

    act(() => {
      result.current.reset()
    })

    expect(result.current.integrationId).toBe("")
    expect(result.current.history).toEqual([])
    expect(result.current.currentQuestion).toBeNull()
    expect(result.current.isComplete).toBe(false)
    expect(result.current.error).toBeNull()
    expect(result.current.ordered).toBe(false)
  })

  test("confirm calls createOrder with every answer and onOrderCreated", async () => {
    const onOrderCreated = vi.fn()
    const {result} = await renderAnsweredFlow(onOrderCreated)
    mockApiService.createOrder.mockResolvedValue(mockConfirmation)

    await act(async () => {
      await result.current.confirm()
    })

    expect(mockApiService.createOrder).toHaveBeenCalledWith({
      integrationId: "type-1",
      requestedBy: CURRENT_USER,
      answers: [
        {questionId: "q-name", answerId: null, answerValue: "Test Company"},
        {questionId: "q-env", answerId: "opt-sandbox", answerValue: null},
        {questionId: "q-env", answerId: "opt-dev", answerValue: null},
      ],
    })
    expect(onOrderCreated).toHaveBeenCalledTimes(1)
    expect(result.current.ordered).toBe(true)
    expect(result.current.orderId).toBe("order-1")
    expect(result.current.submitting).toBe(false)
  })

  test("confirm ignores a second click while the order is being created", async () => {
    const onOrderCreated = vi.fn()
    const {result} = await renderAnsweredFlow(onOrderCreated)
    let resolveOrder: (value: OrderConfirmation) => void = () => {}
    mockApiService.createOrder.mockReturnValue(new Promise((resolve) => (resolveOrder = resolve)))

    let first: Promise<void> = Promise.resolve()
    act(() => {
      first = result.current.confirm()
      void result.current.confirm()
    })
    expect(result.current.submitting).toBe(true)

    await act(async () => {
      resolveOrder(mockConfirmation)
      await first
    })

    expect(mockApiService.createOrder).toHaveBeenCalledTimes(1)
    expect(onOrderCreated).toHaveBeenCalledTimes(1)
    expect(result.current.submitting).toBe(false)
  })

  test("confirm sets error and does not call onOrderCreated when createOrder throws", async () => {
    const onOrderCreated = vi.fn()
    const {result} = await renderAnsweredFlow(onOrderCreated)
    mockApiService.createOrder.mockRejectedValue(new ApiRequestError("Partner name already used", "q-name"))

    await act(async () => {
      await result.current.confirm()
    })

    expect(onOrderCreated).not.toHaveBeenCalled()
    expect(result.current.ordered).toBe(false)
    expect(result.current.fieldError).toEqual({questionId: "q-name", message: "Partner name already used"})
    expect(result.current.submitting).toBe(false)
  })

  test("confirm can be tried again after it failed", async () => {
    const {result} = await renderAnsweredFlow()
    mockApiService.createOrder.mockRejectedValueOnce(new Error("Server down")).mockResolvedValueOnce(mockConfirmation)

    await act(async () => {
      await result.current.confirm()
    })
    expect(result.current.error).toBe("Server down")

    await act(async () => {
      await result.current.confirm()
    })

    expect(mockApiService.createOrder).toHaveBeenCalledTimes(2)
    expect(result.current.ordered).toBe(true)
    expect(result.current.error).toBeNull()
  })

  test("start after an order clears ordered and orderId", async () => {
    const {result} = await renderAnsweredFlow()
    mockApiService.createOrder.mockResolvedValue(mockConfirmation)
    await act(async () => {
      await result.current.confirm()
    })
    mockApiService.getNextQuestion.mockResolvedValue(next(mockTextQuestion))

    await act(async () => {
      result.current.start("type-1")
    })

    await waitFor(() => {
      expect(result.current.ordered).toBe(false)
    })
    expect(result.current.orderId).toBeNull()
  })
})
