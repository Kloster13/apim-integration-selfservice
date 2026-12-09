import type { AnsweredStep } from "../../hooks/useQuestionFlow";

type OrderSummaryProps = {
  steps: AnsweredStep[];
  ordered: boolean;
  onConfirm: () => void;
  onBack: () => void;
  onNewOrder: () => void;
};

const OrderSummary = ({
  steps,
  ordered,
  onConfirm,
  onBack,
  onNewOrder,
}: OrderSummaryProps) => {
  return (
    <div className="order-summary">
      <ul className="order-summary__list">
        {steps.map((step) => (
          <li key={step.question.id} className="order-summary__row">
            <span className="order-summary__question">{step.question.text}</span>
            <span className="order-summary__answer">{step.value}</span>
          </li>
        ))}
      </ul>

      {ordered ? (
        <div className="order-summary__actions">
          <p className="order-summary__success">Order created.</p>
          <button className="button" onClick={onNewOrder}>
            New order
          </button>
        </div>
      ) : (
        <div className="order-summary__actions">
          <button className="button" onClick={onBack}>
            Back
          </button>
          <button className="button button--primary" onClick={onConfirm}>
            Confirm
          </button>
        </div>
      )}
    </div>
  );
};

export default OrderSummary;
