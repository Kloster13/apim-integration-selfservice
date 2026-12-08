import type { OrderStepStatus } from "../../types";

type OrderStepRowProps = {
  step: OrderStepStatus;
};

const OrderStepRow = ({ step }: OrderStepRowProps) => {
  return (
    <li>
      {step.serviceName}: {step.status}
      {step.errorUserMessage && (
        <p style={{ color: "red" }}>{step.errorUserMessage}</p>
      )}
    </li>
  );
};

export default OrderStepRow;
