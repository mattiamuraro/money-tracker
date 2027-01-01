using System.Globalization;
using System.Text;

namespace MoneyTracker.BusinessLogic.Features.Amazon.Shared;

/// <summary>Text helpers for the Amazon reconciliation.</summary>
public static class AmazonText
{
    public const int DescriptionMaxLength = 100;

    /// <summary>Order number in its canonical form (trimmed, upper case).</summary>
    public static string NormalizeOrderNumber(string orderNumber) => orderNumber.Trim().ToUpperInvariant();

    /// <summary>
    /// Description that tells what was bought: "Amazon - first product", plus "(+N)" for the other
    /// products of the order, cut to the payment description length.
    /// </summary>
    public static string BuildDescription(IReadOnlyList<string> titles)
    {
        var first = titles.Select(t => CollapseSpaces(t)).FirstOrDefault(t => t.Length > 0);
        if (first is null)
            return "Amazon";

        var suffix = titles.Count > 1 ? $" (+{titles.Count - 1})" : string.Empty;
        var prefix = "Amazon - ";
        var room = DescriptionMaxLength - prefix.Length - suffix.Length;
        if (first.Length > room)
            first = first[..(room - 1)].TrimEnd() + "…";

        return prefix + first + suffix;
    }

    /// <summary>Lower case, no accents, only letters and digits separated by single spaces.</summary>
    public static string NormalizeTitle(string title)
    {
        var decomposed = title.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var pendingSpace = false;

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsLetterOrDigit(c))
            {
                if (pendingSpace && builder.Length > 0)
                    builder.Append(' ');
                builder.Append(char.ToLowerInvariant(c));
                pendingSpace = false;
            }
            else
            {
                pendingSpace = true;
            }
        }

        return builder.ToString();
    }

    /// <summary>Significant words of a title: at least three characters and not only digits.</summary>
    public static HashSet<string> Tokens(string title) =>
        NormalizeTitle(title)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 3 && !w.All(char.IsDigit))
            .ToHashSet();

    private static string CollapseSpaces(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
