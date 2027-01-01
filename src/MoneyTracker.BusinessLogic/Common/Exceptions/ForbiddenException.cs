using MoneyTracker.BusinessLogic.Common.Localization;

namespace MoneyTracker.BusinessLogic.Common.Exceptions;

/// <summary>
/// The caller is identified (or identification is irrelevant) but the operation is not allowed.
/// Mapped to HTTP 403.
/// </summary>
public sealed class ForbiddenException : Exception, ILocalizedException
{
    public ForbiddenException(string message)
        : base(message)
    {
    }

    public ForbiddenException(LocalizedMessage message)
        : base(message.ToString())
    {
        LocalizedMessage = message;
    }

    public LocalizedMessage? LocalizedMessage { get; }
}
