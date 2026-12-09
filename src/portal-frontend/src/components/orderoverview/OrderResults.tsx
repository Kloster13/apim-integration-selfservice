import type { EnvironmentResult } from "../../types";

type OrderResultsProps = {
  results: EnvironmentResult[];
};

// What was set up for a completed order, one block per environment
const OrderResults = ({ results }: OrderResultsProps) => {
  return (
    <section className="order-results">
      <h4 className="order-results__title">Results</h4>
      {results.map((result) => (
        <div key={result.environment} className="order-results__environment">
          <h5 className="order-results__environment-name">{result.environment}</h5>
          <dl className="order-results__items">
            {result.items.map((item) => (
              <div key={item.label} className="order-results__item">
                <dt className="order-results__label">{item.label}</dt>
                <dd className="order-results__value">{item.value}</dd>
              </div>
            ))}
          </dl>
        </div>
      ))}
    </section>
  );
};

export default OrderResults;
