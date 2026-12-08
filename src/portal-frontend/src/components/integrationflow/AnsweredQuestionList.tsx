import type { AnsweredStep } from "../../hooks/useQuestionFlow";
import AnsweredQuestionCard from "./AnsweredQuestionCard";

type AnsweredQuestionListProps = {
  steps: AnsweredStep[];
};

const AnsweredQuestionList = ({ steps }: AnsweredQuestionListProps) => {
  return (
    <div className="answered-list">
      {steps.map((step) => (
        <AnsweredQuestionCard key={step.question.id} step={step} />
      ))}
    </div>
  );
};

export default AnsweredQuestionList;
