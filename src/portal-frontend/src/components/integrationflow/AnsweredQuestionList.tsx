import type {
  AnswerInput,
  AnsweredStep,
  FieldError,
} from "../../hooks/useQuestionFlow";
import AnsweredQuestionCard from "./AnsweredQuestionCard";
import QuestionForm from "./QuestionForm";

type AnsweredQuestionListProps = {
  steps: AnsweredStep[];
  editingIndex: number | null;
  fieldError: FieldError | null;
  onEdit: (index: number) => void;
  onSaveEdit: (index: number, input: AnswerInput) => void;
  onCancelEdit: () => void;
};

const AnsweredQuestionList = ({
  steps,
  editingIndex,
  fieldError,
  onEdit,
  onSaveEdit,
  onCancelEdit,
}: AnsweredQuestionListProps) => {
  return (
    <div className="answered-list">
      {steps.map((step, index) => {
        const error =
          fieldError?.questionId === step.question.id ? fieldError.message : null;
        return index === editingIndex ? (
          <QuestionForm
            key={step.question.id}
            question={step.question}
            initialInput={step.input}
            submitLabel="Save"
            serverError={error}
            onSubmit={(input) => onSaveEdit(index, input)}
            onCancel={onCancelEdit}
          />
        ) : (
          <AnsweredQuestionCard
            key={step.question.id}
            step={step}
            error={error}
            onEdit={() => onEdit(index)}
          />
        );
      })}
    </div>
  );
};

export default AnsweredQuestionList;
