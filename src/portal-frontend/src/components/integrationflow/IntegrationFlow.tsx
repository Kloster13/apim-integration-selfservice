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
    orderId,
    submitting,
    error: flowError,
    fieldError,
    start,
    submit,
    startEdit,
    cancelEdit,
    saveEdit,
    reset,
    confirm,
  } = useQuestionFlow(onOrderCreated);

  // An error about a question that is not on screen is shown above the flow instead
  const shownQuestionIds = [
    ...history.map((step) => step.question.id),
    ...(currentQuestion ? [currentQuestion.id] : []),
  ];
  const unplacedFieldError =
    fieldError && !shownQuestionIds.includes(fieldError.questionId)
      ? fieldError.message
      : null;

  return (
    <section className="panel integration-flow">
      <div className="panel__header">
        <h2 className="panel__title">
          {isComplete ? "Summary" : "New integration"}
        </h2>
      </div>

      <div className="panel__body">
        <ErrorMessage
          message={integrationsError ?? flowError ?? unplacedFieldError}
        />

        {isComplete ? (
          <OrderSummary
            steps={history}
            ordered={ordered}
            orderId={orderId}
            submitting={submitting}
            fieldError={fieldError}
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
              fieldError={fieldError}
              onEdit={startEdit}
              onSaveEdit={saveEdit}
              onCancelEdit={cancelEdit}
            />

            {currentQuestion && (
              <QuestionForm
                key={currentQuestion.id}
                question={currentQuestion}
                submitLabel="Next"
                serverError={
                  fieldError?.questionId === currentQuestion.id
                    ? fieldError.message
                    : null
                }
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
