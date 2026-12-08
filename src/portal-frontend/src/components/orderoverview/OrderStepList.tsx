import type { OrderStepStatus } from "../../types";
import OrderStepRow from "./OrderStepRow";

type OrderStepListProps = {
  steps: OrderStepStatus[];
};

const OrderStepList = ({ steps }: OrderStepListProps) => {
  const sortedSteps = [...steps].sort((a, b) => a.stepOrder - b.stepOrder);

  return (
    <ul className="step-list">
      {sortedSteps.map((step) => (
        <OrderStepRow key={step.id} step={step} />
      ))}
    </ul>
  );
};

export default OrderStepList;
