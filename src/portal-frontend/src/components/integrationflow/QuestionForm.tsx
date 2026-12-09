import { useState } from "react";
import type { AnswerInput } from "../../hooks/useQuestionFlow";
import { QuestionType, TextFormat } from "../../types";
import type { Question } from "../../types";
import { validateAnswer } from "../../validation/validateAnswer";
import ErrorMessage from "../common/ErrorMessage";
import ChoiceAnswer from "./answertypes/ChoiceAnswer";
import TextAnswer from "./answertypes/TextAnswer";

type QuestionFormProps = {
  question: Question;
  initialInput?: AnswerInput;
  submitLabel: string;
  // A validation error from the backend about this question
  serverError?: string | null;
  onSubmit: (input: AnswerInput) => void;
  onCancel?: () => void;
};

const QuestionForm = ({
  question,
  initialInput,
  submitLabel,
  serverError = null,
  onSubmit,
  onCancel,
}: QuestionFormProps) => {
  const [text, setText] = useState(initialInput?.text ?? "");
  const [picked, setPicked] = useState<string[]>(initialInput?.picked ?? []);
  const [validationError, setValidationError] = useState<string | null>(null);

  const isText = question.questionType === QuestionType.TextInput;
  const isUrl = question.textFormat === TextFormat.Url;

  function handleTextChange(value: string) {
    setText(value);
    setValidationError(null);
  }

  function handlePickedChange(value: string[]) {
    setPicked(value);
    setValidationError(null);
  }

  function handleSubmit() {
    const input = { text, picked };
    const error = validateAnswer(question, input);
    if (error) {
      setValidationError(error);
      return;
    }
    onSubmit(input);
  }

  return (
    <div className="question-form">
      <p className="question-form__text">
        {question.text}
        {question.isRequired && (
          <span className="question-form__required"> *</span>
        )}
      </p>

      {isText ? (
        <TextAnswer
          value={text}
          type={isUrl ? "url" : "text"}
          onChange={handleTextChange}
        />
      ) : (
        <ChoiceAnswer
          question={question}
          picked={picked}
          onChange={handlePickedChange}
        />
      )}

      <ErrorMessage message={validationError ?? serverError} />

      <div className="question-form__actions">
        <button className="button button--primary" onClick={handleSubmit}>
          {submitLabel}
        </button>
        {onCancel && (
          <button className="button" onClick={onCancel}>
            Cancel
          </button>
        )}
      </div>
    </div>
  );
};

export default QuestionForm;
