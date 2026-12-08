import { CURRENT_USER } from "../../currentUser";
import { useOrderStatus } from "../../hooks/useOrderStatus";
import ErrorMessage from "../common/ErrorMessage";
import OrderStatusCard from "./OrderStatusCard";
import "./OrderOverview.scss";

const OrderStatusOverview = () => {
  const { orders, error, reload } = useOrderStatus(CURRENT_USER);

  return (
    <section className="panel order-overview">
      <div className="panel__header">
        <h2 className="panel__title">My orders</h2>
        <button className="button" onClick={reload}>
          Refresh
        </button>
      </div>

      <div className="panel__body">
        <ErrorMessage message={error} />

        {orders.length === 0 ? (
          <p className="status-text">No orders yet</p>
        ) : (
          orders.map((order) => <OrderStatusCard key={order.id} order={order} />)
        )}
      </div>
    </section>
  );
};

export default OrderStatusOverview;
