import { useIntegrations } from "../../hooks/useIntegrations";
import { useQuestionFlow } from "../../hooks/useQuestionFlow";
import AnsweredQuestionList from "./AnsweredQuestionList";
import CurrentQuestion from "./CurrentQuestion";
import ErrorMessage from "../common/ErrorMessage";
import IntegrationSelect from "./IntegrationSelect";
import OrderSummary from "./OrderSummary";
import "./IntegrationFlow.scss";

type IntegrationFlowProps = {
  onOrderCreated: () => void;
};

const IntegrationFlow = ({ onOrderCreated }: IntegrationFlowProps) => {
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
    back,
    reset,
    confirm,
  } = useQuestionFlow(onOrderCreated);

  return (
    <section className="panel integration-flow">
      <div className="panel__header">
        <h2 className="panel__title">
          {isComplete ? "Summary" : "New integration"}
        </h2>
      </div>

      <div className="panel__body">
        <ErrorMessage message={integrationsError ?? flowError} />

        {isComplete ? (
          <OrderSummary
            steps={history}
            ordered={ordered}
            onConfirm={confirm}
            onBack={back}
            onNewOrder={reset}
          />
        ) : (
          <>
            <IntegrationSelect
              integrations={integrations}
              value={integrationId}
              onSelect={start}
            />

            <AnsweredQuestionList steps={history} />

            {currentQuestion && (
              <CurrentQuestion
                key={currentQuestion.id}
                question={currentQuestion}
                onSubmit={submit}
              />
            )}
          </>
        )}
      </div>
    </section>
  );
};

export default IntegrationFlow;
