import type { AnsweredStep } from "../../hooks/useQuestionFlow";
import ErrorMessage from "../common/ErrorMessage";

type AnsweredQuestionCardProps = {
  step: AnsweredStep;
  error: string | null;
  onEdit: () => void;
};

const AnsweredQuestionCard = ({ step, error, onEdit }: AnsweredQuestionCardProps) => {
  return (
    <div className="answered-card">
      <div className="answered-card__header">
        <span className="answered-card__question">{step.question.text}</span>
        <button className="button answered-card__edit" onClick={onEdit}>
          Edit
        </button>
      </div>
      <span className="answered-card__answer">{step.value}</span>
      <ErrorMessage message={error} />
    </div>
  );
};

export default AnsweredQuestionCard;
