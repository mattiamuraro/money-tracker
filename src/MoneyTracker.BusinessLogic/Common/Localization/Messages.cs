using System.Globalization;
using System.Resources;

namespace MoneyTracker.BusinessLogic.Common.Localization;

/// <summary>
/// User-facing business and validation messages, resolved in the UI culture of the current
/// request (set by the API from the Accept-Language header). English is the neutral language.
/// </summary>
public static class Messages
{
    private static readonly ResourceManager ResourceManager = new(
        "MoneyTracker.BusinessLogic.Common.Localization.Messages",
        typeof(Messages).Assembly);

    /// <summary>Message in the current UI culture.</summary>
    public static string Get(string key, params object?[] args)
        => Format(CultureInfo.CurrentUICulture, key, args);

    /// <summary>Message in the given culture; the invariant culture returns the English text.</summary>
    public static string Format(CultureInfo culture, string key, params object?[] args)
    {
        var template = ResourceManager.GetString(key, culture) ?? key;
        return args.Length == 0 ? template : string.Format(culture, template, args);
    }
}

/// <summary>
/// A message key plus its arguments, carried by business exceptions: logs keep the English text,
/// while the API translates it for the client.
/// </summary>
public sealed class LocalizedMessage
{
    private LocalizedMessage(string key, object?[] args)
    {
        Key = key;
        Args = args;
    }

    public string Key { get; }

    public IReadOnlyList<object?> Args { get; }

    public static LocalizedMessage Of(string key, params object?[] args) => new(key, args);

    public string ToString(CultureInfo culture) => Messages.Format(culture, Key, [.. Args]);

    /// <summary>English text, used as the exception message.</summary>
    public override string ToString() => ToString(CultureInfo.InvariantCulture);
}

/// <summary>Exception whose client-facing message can be translated.</summary>
public interface ILocalizedException
{
    LocalizedMessage? LocalizedMessage { get; }
}
