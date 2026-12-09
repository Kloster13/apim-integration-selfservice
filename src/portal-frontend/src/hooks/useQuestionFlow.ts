import { useRef, useState } from "react";
import { createOrder, getNextQuestion } from "../apiService";
import { CURRENT_USER } from "../currentUser";
import { QuestionType } from "../types";
import type { FlowState, Question, QuestionAnswer } from "../types";

export type AnswerInput = {
  text: string;
  picked: string[];
};

export type AnsweredStep = {
  question: Question;
  input: AnswerInput;
  answers: QuestionAnswer[];
  value: string;
};

function toAnsweredStep(question: Question, input: AnswerInput): AnsweredStep {
  if (question.questionType === QuestionType.TextInput) {
    return {
      question,
      input,
      answers: [{ questionId: question.id, answerId: null, answerValue: input.text }],
      value: input.text,
    };
  }

  const pickedOptions = question.options.filter((o) => input.picked.includes(o.id));
  return {
    question,
    input,
    answers: pickedOptions.map((o) => ({
      questionId: question.id,
      answerId: o.id,
      answerValue: null,
    })),
    value: pickedOptions.map((o) => o.label).join(", "),
  };
}

function fetchFlow(integrationId: string, steps: AnsweredStep[]) {
  return getNextQuestion({
    integrationId,
    requestedBy: CURRENT_USER,
    answers: steps.flatMap((step) => step.answers),
  });
}

export function useQuestionFlow(onOrderCreated: () => void) {
  const [integrationId, setIntegrationId] = useState("");
  const [history, setHistory] = useState<AnsweredStep[]>([]);
  const [flow, setFlow] = useState<FlowState | null>(null);
  const [editingIndex, setEditingIndex] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [ordered, setOrdered] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const submittingRef = useRef(false);

  async function send(id: string, newHistory: AnsweredStep[]) {
    try {
      setError(null);
      setFlow(await fetchFlow(id, newHistory));
      setHistory(newHistory);
      setOrdered(false);
    } catch (e) {
      setError((e as Error).message);
    }
  }

  function start(id: string) {
    setIntegrationId(id);
    setEditingIndex(null);
    send(id, []);
  }

  function submit(input: AnswerInput) {
    const question = flow?.nextQuestion;
    if (!question) return;
    send(integrationId, [...history, toAnsweredStep(question, input)]);
  }

  function startEdit(index: number) {
    setEditingIndex(index);
  }

  function cancelEdit() {
    setEditingIndex(null);
  }

  // Keeps the answers before the edited one, then reuses old answers
  // for as long as the backend asks questions that were answered before.
  async function saveEdit(index: number, input: AnswerInput) {
    try {
      setError(null);
      let steps = [...history.slice(0, index), toAnsweredStep(history[index].question, input)];
      let nextFlow = await fetchFlow(integrationId, steps);

      while (nextFlow.nextQuestion) {
        const nextId = nextFlow.nextQuestion.id;
        const previous = history.find((step) => step.question.id === nextId);
        if (!previous) break;

        steps = [...steps, previous];
        nextFlow = await fetchFlow(integrationId, steps);
      }

      setHistory(steps);
      setFlow(nextFlow);
      setEditingIndex(null);
    } catch (e) {
      setError((e as Error).message);
    }
  }

  function reset() {
    setIntegrationId("");
    setHistory([]);
    setFlow(null);
    setEditingIndex(null);
    setError(null);
    setOrdered(false);
  }

  async function confirm() {
    // The ref stops a second click that lands before React has re-rendered the disabled button
    if (submittingRef.current) return;
    submittingRef.current = true;
    setSubmitting(true);
    try {
      setError(null);
      await createOrder({
        integrationId,
        requestedBy: CURRENT_USER,
        answers: history.flatMap((step) => step.answers),
      });
      setOrdered(true);
      onOrderCreated();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      submittingRef.current = false;
      setSubmitting(false);
    }
  }

  const isEditing = editingIndex !== null;

  return {
    integrationId,
    history,
    currentQuestion: isEditing ? null : (flow?.nextQuestion ?? null),
    isComplete: !isEditing && (flow?.isComplete ?? false),
    editingIndex,
    ordered,
    submitting,
    error,
    start,
    submit,
    startEdit,
    cancelEdit,
    saveEdit,
    reset,
    confirm,
  };
}
