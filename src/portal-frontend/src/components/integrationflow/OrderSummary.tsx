import type { AnsweredStep, FieldError } from "../../hooks/useQuestionFlow";
import ErrorMessage from "../common/ErrorMessage";

type OrderSummaryProps = {
  steps: AnsweredStep[];
  ordered: boolean;
  orderId: string | null;
  submitting: boolean;
  fieldError: FieldError | null;
  onConfirm: () => void;
  onEdit: (index: number) => void;
  onNewOrder: () => void;
};

const OrderSummary = ({
  steps,
  ordered,
  orderId,
  submitting,
  fieldError,
  onConfirm,
  onEdit,
  onNewOrder,
}: OrderSummaryProps) => {
  return (
    <div className="order-summary">
      <ul className="order-summary__list">
        {steps.map((step, index) => (
          <li key={step.question.id} className="order-summary__row">
            <div className="order-summary__header">
              <span className="order-summary__question">{step.question.text}</span>
              {!ordered && (
                <button
                  className="button order-summary__edit"
                  disabled={submitting}
                  onClick={() => onEdit(index)}
                >
                  Edit
                </button>
              )}
            </div>
            <span className="order-summary__answer">{step.value}</span>
            {fieldError?.questionId === step.question.id && (
              <ErrorMessage message={fieldError.message} />
            )}
          </li>
        ))}
      </ul>

      {ordered ? (
        <div className="order-summary__actions">
          <p className="order-summary__success">
            Order created.
            {orderId && <> Your order ID is <strong>{orderId}</strong>.</>}
          </p>
          <button className="button" onClick={onNewOrder}>
            New order
          </button>
        </div>
      ) : (
        <div className="order-summary__actions">
          <button
            className="button"
            disabled={submitting}
            onClick={() => onEdit(steps.length - 1)}
          >
            Back
          </button>
          <button
            className="button button--primary"
            disabled={submitting}
            onClick={onConfirm}
          >
            {submitting ? "Ordering…" : "Confirm"}
          </button>
        </div>
      )}
    </div>
  );
};

export default OrderSummary;
