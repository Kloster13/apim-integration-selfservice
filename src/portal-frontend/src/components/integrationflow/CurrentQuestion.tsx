import { useState } from "react";
import type { AnswerInput } from "../../hooks/useQuestionFlow";
import { QuestionType } from "../../types";
import type { Question } from "../../types";
import ChoiceAnswer from "./answertypes/ChoiceAnswer";
import TextAnswer from "./answertypes/TextAnswer";

type CurrentQuestionProps = {
  question: Question;
  onSubmit: (input: AnswerInput) => void;
};

const CurrentQuestion = ({ question, onSubmit }: CurrentQuestionProps) => {
  const [text, setText] = useState("");
  const [picked, setPicked] = useState<string[]>([]);

  const isText = question.questionType === QuestionType.TextInput;

  return (
    <div className="current-question">
      <p className="current-question__text">
        {question.text}
        {question.isRequired && (
          <span className="current-question__required"> *</span>
        )}
      </p>

      {isText ? (
        <TextAnswer value={text} onChange={setText} />
      ) : (
        <ChoiceAnswer
          question={question}
          picked={picked}
          onChange={setPicked}
        />
      )}

      <div className="current-question__actions">
        <button
          className="button button--primary"
          onClick={() => onSubmit({ text, picked })}
        >
          Next
        </button>
      </div>
    </div>
  );
};

export default CurrentQuestion;
