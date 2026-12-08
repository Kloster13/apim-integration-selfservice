import type { AnsweredStep } from "../../hooks/useQuestionFlow";

type AnsweredQuestionCardProps = {
  step: AnsweredStep;
};

const AnsweredQuestionCard = ({ step }: AnsweredQuestionCardProps) => {
  return (
    <div className="answered-card">
      <span className="answered-card__question">{step.question.text}</span>
      <span className="answered-card__answer">{step.value}</span>
    </div>
  );
};

export default AnsweredQuestionCard;
