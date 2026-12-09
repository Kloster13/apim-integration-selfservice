import type { OrderStepStatus } from "../../types";
import OrderStepRow from "./OrderStepRow";

type OrderStepListProps = {
  steps: OrderStepStatus[];
};

// Steps after a failed step are never run, so they are not shown
function visibleSteps(steps: OrderStepStatus[]) {
  const sorted = [...steps].sort((a, b) => a.stepOrder - b.stepOrder);
  const failedIndex = sorted.findIndex((step) => step.status === "Failed");
  return failedIndex === -1 ? sorted : sorted.slice(0, failedIndex + 1);
}

const OrderStepList = ({ steps }: OrderStepListProps) => {
  return (
    <ul className="step-list">
      {visibleSteps(steps).map((step) => (
        <OrderStepRow key={step.id} step={step} />
      ))}
    </ul>
  );
};

export default OrderStepList;
