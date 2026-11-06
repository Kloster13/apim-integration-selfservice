

// The Vite template enables erasableSyntaxOnly, so we use a const object instead of `enum`.
export const QuestionType = {
  TextInput: 0,
  SingleChoice: 1,
  MultipleChoice: 2,
} as const
export type QuestionType = (typeof QuestionType)[keyof typeof QuestionType]

// ---------- From the server ----------
// GET /api/integrations
export interface IntegrationSummary {
  id: string
  name: string
  description: string
}

export interface Question {
  id: string
  order: number
  text: string
  questionType: QuestionType
  isRequired: boolean
  isStart: boolean
  options: AnswerOption[]
}

export interface AnswerOption {
  id: string
  label: string
  value: string
}

// POST /api/integrations/next
export interface FlowState {
  nextQuestion: Question | null
  answers: QuestionAnswer[]
  isComplete: boolean
}

// POST /api/orders (the backend currently returns an empty object)
export type OrderConfirmation = Record<string, never>

// Error response from ExceptionHandlingMiddleware (400/404/500)
export interface ApiError {
  error: string
  questionId?: string // set on FlowValidationException
}

// ---------- To the server ----------
// An answer to a single question.
// SingleChoice/MultipleChoice: answerId = the selected option. TextInput: answerValue = the text.
export interface QuestionAnswer {
  questionId: string
  answerId: string | null
  answerValue: string | null
}

export interface NextQuestionRequest {
  integrationId: string
  requestedBy: string
  answers: QuestionAnswer[]
}

export interface CreateOrderRequest {
  integrationId: string
  requestedBy: string
  answers: QuestionAnswer[]
}
