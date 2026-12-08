import type { OrderStepStatus } from "../../types";
import StatusBadge from "../common/StatusBadge";

type OrderStepRowProps = {
  step: OrderStepStatus;
};

const OrderStepRow = ({ step }: OrderStepRowProps) => {
  return (
    <li className="step-row">
      <span className="step-row__name">{step.serviceName}</span>
      <StatusBadge status={step.status} />
      {step.errorUserMessage && (
        <p className="step-row__error">{step.errorUserMessage}</p>
      )}
    </li>
  );
};

export default OrderStepRow;
