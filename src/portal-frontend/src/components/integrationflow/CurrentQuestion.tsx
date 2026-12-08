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
    <div>
      <p>
        {question.text}
        {question.isRequired && " *"}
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

      <button onClick={() => onSubmit({ text, picked })}>Next</button>
    </div>
  );
};

export default CurrentQuestion;
