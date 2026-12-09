import type { AnsweredStep } from "../../hooks/useQuestionFlow";

type AnsweredQuestionCardProps = {
  step: AnsweredStep;
  onEdit: () => void;
};

const AnsweredQuestionCard = ({ step, onEdit }: AnsweredQuestionCardProps) => {
  return (
    <div className="answered-card">
      <div className="answered-card__header">
        <span className="answered-card__question">{step.question.text}</span>
        <button className="button answered-card__edit" onClick={onEdit}>
          Edit
        </button>
      </div>
      <span className="answered-card__answer">{step.value}</span>
    </div>
  );
};

export default AnsweredQuestionCard;
