using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Common.Exceptions;

public sealed class ConflictException : Exception, ILocalizedException
{
    public ConflictException(
        LocalizedMessage message,
        string? errorCode = null,
        string? entityName = null,
        string? entityId = null,
        Exception? innerException = null)
        : this(message.ToString(), errorCode, entityName, entityId, innerException)
    {
        LocalizedMessage = message;
    }

    public ConflictException(
        string message,
        string? errorCode = null,
        string? entityName = null,
        string? entityId = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        EntityName = entityName;
        EntityId = entityId;
    }

    public LocalizedMessage? LocalizedMessage { get; }

    public string? ErrorCode { get; }

    public string? EntityName { get; }

    public string? EntityId { get; }
}