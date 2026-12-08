import IntegrationFlow from "./components/integrationflow/IntegrationFlow";
import OrderStatusOverview from "./components/orderoverview/OrderStatusOverview";

function App() {
  return (
    <div className="app-layout">
      <IntegrationFlow />
      <OrderStatusOverview />
    </div>
  );
}

export default App;
