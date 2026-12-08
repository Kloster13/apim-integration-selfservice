import type { IntegrationSummary } from "../../types";

type IntegrationSelectProps = {
  integrations: IntegrationSummary[];
  value: string;
  onSelect: (id: string) => void;
};

const IntegrationSelect = ({
  integrations,
  value,
  onSelect,
}: IntegrationSelectProps) => {
  return (
    <select
      className="form-control integration-select"
      value={value}
      onChange={(e) => onSelect(e.target.value)}
    >
      <option value="" disabled>
        Select an integration...
      </option>
      {integrations.map((integration) => (
        <option key={integration.id} value={integration.id}>
          {integration.name}
        </option>
      ))}
    </select>
  );
};

export default IntegrationSelect;
