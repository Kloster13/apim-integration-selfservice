import type { AnsweredStep } from "../../hooks/useQuestionFlow";

type OrderSummaryProps = {
  steps: AnsweredStep[];
  ordered: boolean;
  onConfirm: () => void;
};

const OrderSummary = ({ steps, ordered, onConfirm }: OrderSummaryProps) => {
  return (
    <div>
      <h3>Summary</h3>
      <ul>
        {steps.map((step) => (
          <li key={step.question.id}>
            <b>{step.question.text}</b>: {step.value}
          </li>
        ))}
      </ul>

      {ordered ? (
        <p>Order created.</p>
      ) : (
        <button onClick={onConfirm}>Confirm</button>
      )}
    </div>
  );
};

export default OrderSummary;
