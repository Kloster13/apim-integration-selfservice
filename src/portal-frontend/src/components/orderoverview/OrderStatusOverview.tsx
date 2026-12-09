import type { OrderStatus } from "../../types";
import ErrorMessage from "../common/ErrorMessage";
import OrderStatusCard from "./OrderStatusCard";
import "./OrderOverview.scss";

type OrderStatusOverviewProps = {
  orders: OrderStatus[];
  error: string | null;
  onRefresh: () => void;
};

const OrderStatusOverview = ({ orders, error, onRefresh }: OrderStatusOverviewProps) => {
  return (
    <section className="panel order-overview">
      <div className="panel__header">
        <h2 className="panel__title">My orders</h2>
        <button className="button" onClick={onRefresh}>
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
