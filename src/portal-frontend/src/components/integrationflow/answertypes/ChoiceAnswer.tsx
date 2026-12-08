import { QuestionType } from "../../../types";
import type { Question } from "../../../types";

type ChoiceAnswerProps = {
  question: Question;
  picked: string[];
  onChange: (picked: string[]) => void;
};

const ChoiceAnswer = ({ question, picked, onChange }: ChoiceAnswerProps) => {
  const single = question.questionType === QuestionType.SingleChoice;

  function handleChange(optionId: string, checked: boolean) {
    if (single) {
      onChange([optionId]);
    } else if (checked) {
      onChange([...picked, optionId]);
    } else {
      onChange(picked.filter((id) => id !== optionId));
    }
  }

  return (
    <div className="choice-answer">
      {question.options.map((option) => (
        <label key={option.id} className="form-option">
          <input
            type={single ? "radio" : "checkbox"}
            name={question.id}
            checked={picked.includes(option.id)}
            onChange={(e) => handleChange(option.id, e.target.checked)}
          />
          {option.label}
        </label>
      ))}
    </div>
  );
};

export default ChoiceAnswer;
