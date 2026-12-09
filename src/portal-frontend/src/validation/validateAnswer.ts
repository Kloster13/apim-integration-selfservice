import type { AnswerInput } from "../hooks/useQuestionFlow";
import { QuestionType, TextFormat } from "../types";
import type { Question } from "../types";

// Same rules as AnswerValidator in the backend. Returns an error message, or null if the answer is valid.
export function validateAnswer(question: Question, input: AnswerInput): string | null {
  if (question.questionType === QuestionType.TextInput) {
    const text = input.text.trim();

    if (!text) return "This field is required";
    if (question.textFormat === TextFormat.Url && !isHttpsUrl(text)) {
      return "Must be a valid URL starting with https://";
    }
    return null;
  }

  if (question.isRequired && input.picked.length === 0) return "Choose an option";
  return null;
}

function isHttpsUrl(value: string) {
  try {
    return new URL(value).protocol === "https:";
  } catch {
    return false;
  }
}
