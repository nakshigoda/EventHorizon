namespace EventHorizon.Application.Exceptions;

public sealed class RequestValidationException(string message) : Exception(message);

public sealed class ConflictException(string message) : Exception(message);
