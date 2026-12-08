import type { AnsweredStep } from "../../hooks/useQuestionFlow";

type AnsweredQuestionCardProps = {
  step: AnsweredStep;
};

const AnsweredQuestionCard = ({ step }: AnsweredQuestionCardProps) => {
  return (
    <div>
      <p>{step.question.text}</p>
      <p>
        <b>{step.value}</b>
      </p>
    </div>
  );
};

export default AnsweredQuestionCard;
