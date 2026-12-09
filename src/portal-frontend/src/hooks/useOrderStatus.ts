import { useEffect, useState } from "react";
import { getOrderStatus } from "../apiService";
import type { OrderStatus } from "../types";

const POLL_INTERVAL_MS = 3000;

function isActive(order: OrderStatus) {
  return order.status === "Received" || order.status === "InProgress";
}

export function useOrderStatus(requestedBy: string) {
  const [orders, setOrders] = useState<OrderStatus[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);

  useEffect(() => {
    if (!requestedBy) return;
    getOrderStatus(requestedBy)
      .then((result) => {
        setOrders(result);
        setError(null);
      })
      .catch((e: Error) => setError(e.message));
  }, [requestedBy, reloadCount]);

  // While an order is still being processed, fetch again every few seconds
  const hasActiveOrders = orders.some(isActive);

  useEffect(() => {
    if (!hasActiveOrders) return;
    const timer = setInterval(
      () => setReloadCount((count) => count + 1),
      POLL_INTERVAL_MS,
    );
    return () => clearInterval(timer);
  }, [hasActiveOrders]);

  function reload() {
    setReloadCount((count) => count + 1);
  }

  return { orders, error, reload };
}
