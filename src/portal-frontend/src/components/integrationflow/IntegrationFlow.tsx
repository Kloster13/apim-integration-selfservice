import { useIntegrations } from "../../hooks/useIntegrations";
import { useQuestionFlow } from "../../hooks/useQuestionFlow";
import AnsweredQuestionList from "./AnsweredQuestionList";
import ErrorMessage from "../common/ErrorMessage";
import IntegrationSelect from "./IntegrationSelect";
import OrderSummary from "./OrderSummary";
import QuestionForm from "./QuestionForm";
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
    editingIndex,
    ordered,
    submitting,
    error: flowError,
    start,
    submit,
    startEdit,
    cancelEdit,
    saveEdit,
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
            submitting={submitting}
            onConfirm={confirm}
            onEdit={startEdit}
            onNewOrder={reset}
          />
        ) : (
          <>
            <IntegrationSelect
              integrations={integrations}
              value={integrationId}
              onSelect={start}
            />

            <AnsweredQuestionList
              steps={history}
              editingIndex={editingIndex}
              onEdit={startEdit}
              onSaveEdit={saveEdit}
              onCancelEdit={cancelEdit}
            />

            {currentQuestion && (
              <QuestionForm
                key={currentQuestion.id}
                question={currentQuestion}
                submitLabel="Next"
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
