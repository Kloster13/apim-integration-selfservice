import { CURRENT_USER } from "../../currentUser";
import { useOrderStatus } from "../../hooks/useOrderStatus";
import ErrorMessage from "../common/ErrorMessage";
import OrderStatusCard from "./OrderStatusCard";

const OrderStatusOverview = () => {
  const { orders, error, reload } = useOrderStatus(CURRENT_USER);

  return (
    <div>
      <h2>My orders</h2>
      <button onClick={reload}>Refresh</button>
      <ErrorMessage message={error} />

      {orders.length === 0 ? (
        <p>No orders yet</p>
      ) : (
        orders.map((order) => <OrderStatusCard key={order.id} order={order} />)
      )}
    </div>
  );
};

export default OrderStatusOverview;
