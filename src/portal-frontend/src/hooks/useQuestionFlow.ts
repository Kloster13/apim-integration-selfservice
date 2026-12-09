import { useState } from "react";
import { createOrder, getNextQuestion } from "../apiService";
import { CURRENT_USER } from "../currentUser";
import { QuestionType } from "../types";
import type { FlowState, Question, QuestionAnswer } from "../types";

export type AnsweredStep = {
  question: Question;
  answers: QuestionAnswer[];
  value: string;
};

export type AnswerInput = {
  text: string;
  picked: string[];
};

function toAnsweredStep(question: Question, input: AnswerInput): AnsweredStep {
  if (question.questionType === QuestionType.TextInput) {
    return {
      question,
      answers: [{ questionId: question.id, answerId: null, answerValue: input.text }],
      value: input.text,
    };
  }

  const pickedOptions = question.options.filter((o) => input.picked.includes(o.id));
  return {
    question,
    answers: pickedOptions.map((o) => ({
      questionId: question.id,
      answerId: o.id,
      answerValue: null,
    })),
    value: pickedOptions.map((o) => o.label).join(", "),
  };
}

export function useQuestionFlow(onOrderCreated: () => void) {
  const [integrationId, setIntegrationId] = useState("");
  const [history, setHistory] = useState<AnsweredStep[]>([]);
  const [flow, setFlow] = useState<FlowState | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [ordered, setOrdered] = useState(false);

  const answers = history.flatMap((step) => step.answers);

  async function send(id: string, newHistory: AnsweredStep[]) {
    try {
      setError(null);
      const nextFlow = await getNextQuestion({
        integrationId: id,
        requestedBy: CURRENT_USER,
        answers: newHistory.flatMap((step) => step.answers),
      });
      setFlow(nextFlow);
      setHistory(newHistory);
      setOrdered(false);
    } catch (e) {
      setError((e as Error).message);
    }
  }

  function start(id: string) {
    setIntegrationId(id);
    send(id, []);
  }

  function submit(input: AnswerInput) {
    const question = flow?.nextQuestion;
    if (!question) return;
    send(integrationId, [...history, toAnsweredStep(question, input)]);
  }

  function back() {
    send(integrationId, history.slice(0, -1));
  }

  function reset() {
    setIntegrationId("");
    setHistory([]);
    setFlow(null);
    setError(null);
    setOrdered(false);
  }

  async function confirm() {
    try {
      setError(null);
      await createOrder({ integrationId, requestedBy: CURRENT_USER, answers });
      setOrdered(true);
      onOrderCreated();
    } catch (e) {
      setError((e as Error).message);
    }
  }

  return {
    integrationId,
    history,
    currentQuestion: flow?.nextQuestion ?? null,
    isComplete: flow?.isComplete ?? false,
    ordered,
    error,
    start,
    submit,
    back,
    reset,
    confirm,
  };
}
