import type { QuestionHistoryItem } from "../../types";

type OrderQuestionHistoryProps = {
  items: QuestionHistoryItem[];
};

// <details> starts closed and opens on click without any React state
const OrderQuestionHistory = ({ items }: OrderQuestionHistoryProps) => {
  if (items.length === 0) return null;

  return (
    <details className="question-history">
      <summary className="question-history__toggle">
        Your answers ({items.length})
      </summary>
      <dl className="question-history__list">
        {items.map((item, index) => (
          <div key={index} className="question-history__row">
            <dt className="question-history__question">{item.questionText}</dt>
            <dd className="question-history__answer">{item.answerText}</dd>
          </div>
        ))}
      </dl>
    </details>
  );
};

export default OrderQuestionHistory;
