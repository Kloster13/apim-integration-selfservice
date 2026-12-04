namespace key_vault_service_worker;

/// <summary>A temporary failure. The message should be delivered again instead of failing the step.</summary>
public class TransientStepException(Exception inner) : Exception(inner.Message, inner);
