namespace Contracts.Exceptions;

/// <summary>
/// The row was changed by someone else between reading and saving it, so nothing was saved. Read it again and retry.
/// </summary>
public class ConcurrencyConflictException(string message, Exception inner) : Exception(message, inner);
