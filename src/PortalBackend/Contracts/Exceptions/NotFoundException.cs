namespace Contracts.Exceptions;

/// <summary>The requested item does not exist.</summary>
public class NotFoundException(string message) : Exception(message);
