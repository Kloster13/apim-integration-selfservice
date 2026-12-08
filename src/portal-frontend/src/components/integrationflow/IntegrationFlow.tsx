import { useIntegrations } from "../../hooks/useIntegrations";
import { useQuestionFlow } from "../../hooks/useQuestionFlow";
import AnsweredQuestionList from "./AnsweredQuestionList";
import CurrentQuestion from "./CurrentQuestion";
import ErrorMessage from "../common/ErrorMessage";
import IntegrationSelect from "./IntegrationSelect";
import OrderSummary from "./OrderSummary";
import "./IntegrationFlow.scss";

const IntegrationFlow = () => {
  const { integrations, error: integrationsError } = useIntegrations();
  const {
    integrationId,
    history,
    currentQuestion,
    isComplete,
    ordered,
    error: flowError,
    start,
    submit,
    confirm,
  } = useQuestionFlow();

  return (
    <section className="panel integration-flow">
      <div className="panel__header">
        <h2 className="panel__title">New integration</h2>
      </div>

      <div className="panel__body">
        <IntegrationSelect
          integrations={integrations}
          value={integrationId}
          onSelect={start}
        />
        <ErrorMessage message={integrationsError ?? flowError} />

        <AnsweredQuestionList steps={history} />

        {currentQuestion && (
          <CurrentQuestion
            key={currentQuestion.id}
            question={currentQuestion}
            onSubmit={submit}
          />
        )}

        {isComplete && (
          <OrderSummary steps={history} ordered={ordered} onConfirm={confirm} />
        )}
      </div>
    </section>
  );
};

export default IntegrationFlow;
