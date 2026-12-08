import { useEffect, useState } from "react";
import { getOrderStatus } from "../apiService";
import type { OrderStatus } from "../types";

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

  function reload() {
    setReloadCount((count) => count + 1);
  }

  return { orders, error, reload };
}
