import { useState } from "react";
import type { AnswerInput } from "../../hooks/useQuestionFlow";
import { QuestionType } from "../../types";
import type { Question } from "../../types";
import ChoiceAnswer from "./answertypes/ChoiceAnswer";
import TextAnswer from "./answertypes/TextAnswer";

type QuestionFormProps = {
  question: Question;
  initialInput?: AnswerInput;
  submitLabel: string;
  onSubmit: (input: AnswerInput) => void;
  onCancel?: () => void;
};

const QuestionForm = ({
  question,
  initialInput,
  submitLabel,
  onSubmit,
  onCancel,
}: QuestionFormProps) => {
  const [text, setText] = useState(initialInput?.text ?? "");
  const [picked, setPicked] = useState<string[]>(initialInput?.picked ?? []);

  const isText = question.questionType === QuestionType.TextInput;

  return (
    <div className="question-form">
      <p className="question-form__text">
        {question.text}
        {question.isRequired && (
          <span className="question-form__required"> *</span>
        )}
      </p>

      {isText ? (
        <TextAnswer value={text} onChange={setText} />
      ) : (
        <ChoiceAnswer question={question} picked={picked} onChange={setPicked} />
      )}

      <div className="question-form__actions">
        <button
          className="button button--primary"
          onClick={() => onSubmit({ text, picked })}
        >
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
