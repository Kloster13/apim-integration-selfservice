// The Vite template enables erasableSyntaxOnly, so const object instead of `enum`.
export const QuestionType = {
  TextInput: 0,
  SingleChoice: 1,
  MultipleChoice: 2,
} as const;
export type QuestionType = (typeof QuestionType)[keyof typeof QuestionType];

// Only used for TextInput questions
export const TextFormat = {
  None: 0,
  Url: 1,
} as const;
export type TextFormat = (typeof TextFormat)[keyof typeof TextFormat];

// ---------- From the server ----------
// GET /api/integrations
export interface IntegrationSummary {
  id: string;
  name: string;
  description: string;
}

export interface Question {
  id: string;
  order: number;
  text: string;
  questionType: QuestionType;
  textFormat: TextFormat;
  isRequired: boolean;
  isStart: boolean;
  options: AnswerOption[];
}

export interface AnswerOption {
  id: string;
  label: string;
  value: string;
}

// POST /api/integrations/next
export interface FlowState {
  nextQuestion: Question | null;
  answers: QuestionAnswer[];
  isComplete: boolean;
}

// POST /api/orders
export interface OrderConfirmation {
  orderId: string;
}

// Error response from ExceptionHandlingMiddleware (400/404/500)
export interface ApiError {
  error: string;
  questionId?: string; // set on FlowValidationException
}

// Order status
export interface OrderStatus {
  id: string;
  integrationName: string;
  requestedBy: string;
  partnerName: string;
  createdAt: string;
  status: string;
  steps: OrderStepStatus[];
  results: EnvironmentResult[]; // empty unless the order is Completed
  questionHistory: QuestionHistoryItem[];
}

// One question and the answer given when the order was created
export interface QuestionHistoryItem {
  questionText: string;
  answerText: string;
}

// What was set up in one environment. Never contains secrets.
export interface EnvironmentResult {
  environment: string;
  items: ResultItem[];
}

export interface ResultItem {
  label: string;
  value: string;
}

export interface OrderStepStatus {
  id: string;
  stepOrder: number;
  serviceName: string;
  displayName: string;
  description: string | null;
  status: string;
  errorUserMessage: string | null;
}

// ---------- To the server ----------
// An answer to a single question.
// SingleChoice/MultipleChoice: answerId = the selected option. TextInput: answerValue = the text.
export interface QuestionAnswer {
  questionId: string;
  answerId: string | null;
  answerValue: string | null;
}

export interface NextQuestionRequest {
  integrationId: string;
  requestedBy: string;
  answers: QuestionAnswer[];
}

export interface CreateOrderRequest {
  integrationId: string;
  requestedBy: string;
  answers: QuestionAnswer[];
}
