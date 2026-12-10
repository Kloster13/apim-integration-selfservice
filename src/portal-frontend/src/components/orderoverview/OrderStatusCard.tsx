import type { OrderStatus } from "../../types";
import StatusBadge from "../common/StatusBadge";
import OrderQuestionHistory from "./OrderQuestionHistory";
import OrderResults from "./OrderResults";
import OrderStepList from "./OrderStepList";

type OrderStatusCardProps = {
  order: OrderStatus;
};

const OrderStatusCard = ({ order }: OrderStatusCardProps) => {
  return (
    <div className="order-card">
      <div className="order-card__header">
        <h3 className="order-card__name">{order.partnerName}</h3>
        <StatusBadge status={order.status} />
      </div>
      <div className="order-card__meta">
        <span>Integration: {order.integrationName}</span>
        <span>Order ID: {order.id}</span>
        <span>Created {new Date(order.createdAt).toLocaleString()}</span>
      </div>
      <OrderStepList steps={order.steps} />
      {order.results?.length > 0 && <OrderResults results={order.results} />}
      <OrderQuestionHistory items={order.questionHistory ?? []} />
    </div>
  );
};

export default OrderStatusCard;
