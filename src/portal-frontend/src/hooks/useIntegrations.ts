import { useEffect, useState } from "react";
import { getListOfIntegrations } from "../apiService";
import type { IntegrationSummary } from "../types";

export function useIntegrations() {
  const [integrations, setIntegrations] = useState<IntegrationSummary[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getListOfIntegrations()
      .then(setIntegrations)
      .catch((e: Error) => setError(e.message));
  }, []);

  return { integrations, error };
}
