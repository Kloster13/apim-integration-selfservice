import type { AnsweredStep } from "../../hooks/useQuestionFlow";

type OrderSummaryProps = {
  steps: AnsweredStep[];
  ordered: boolean;
  onConfirm: () => void;
};

const OrderSummary = ({ steps, ordered, onConfirm }: OrderSummaryProps) => {
  return (
    <div className="order-summary">
      <h3 className="order-summary__title">Summary</h3>
      <ul className="order-summary__list">
        {steps.map((step) => (
          <li key={step.question.id} className="order-summary__row">
            <span className="order-summary__question">{step.question.text}</span>
            <span className="order-summary__answer">{step.value}</span>
          </li>
        ))}
      </ul>

      {ordered ? (
        <p className="order-summary__success">Order created.</p>
      ) : (
        <button className="button button--primary" onClick={onConfirm}>
          Confirm
        </button>
      )}
    </div>
  );
};

export default OrderSummary;
