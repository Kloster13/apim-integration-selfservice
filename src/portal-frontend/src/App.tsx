import IntegrationFlow from "./components/integrationflow/IntegrationFlow";
import OrderStatusOverview from "./components/orderoverview/OrderStatusOverview";
import { CURRENT_USER } from "./currentUser";
import { useOrderStatus } from "./hooks/useOrderStatus";

function App() {
  const { orders, error, reload } = useOrderStatus(CURRENT_USER);

  return (
    <div className="app-layout">
      <IntegrationFlow onOrderCreated={reload} />
      <OrderStatusOverview orders={orders} error={error} onRefresh={reload} />
    </div>
  );
}

export default App;
