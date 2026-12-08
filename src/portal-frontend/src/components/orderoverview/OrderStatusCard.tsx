import type { OrderStatus } from "../../types";
import OrderStepList from "./OrderStepList";

type OrderStatusCardProps = {
  order: OrderStatus;
};

const OrderStatusCard = ({ order }: OrderStatusCardProps) => {
  return (
    <div>
      <h3>{order.partnerName}</h3>
      <p>
        Status: <b>{order.status}</b>
      </p>
      <p>Created: {new Date(order.createdAt).toLocaleString()}</p>
      <OrderStepList steps={order.steps} />
    </div>
  );
};

export default OrderStatusCard;
