namespace MoneyTracker.BusinessLogic.Common.Exceptions;

/// <summary>
/// The caller is identified (or identification is irrelevant) but the operation is not allowed.
/// Mapped to HTTP 403.
/// </summary>
public sealed class ForbiddenException(string message) : Exception(message);
