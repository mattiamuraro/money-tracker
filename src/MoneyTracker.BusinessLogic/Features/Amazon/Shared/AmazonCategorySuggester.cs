namespace MoneyTracker.BusinessLogic.Features.Amazon.Shared;

/// <summary>Product already reconciled, with the category the user chose for its payment.</summary>
public sealed record LearnedProduct(string Title, Guid CategoryId);

/// <summary>
/// Suggests the category of a charge from the categories the user chose for the same or similar
/// products in previous reconciliations. Each product of the order votes: the same title counts
/// fully, otherwise the most similar reconciled title (at least <see cref="MinSimilarity"/> of shared
/// words) counts by its similarity. No vote, no suggestion: the user picks the category.
/// </summary>
public static class AmazonCategorySuggester
{
    public const double MinSimilarity = 0.5;

    public static Guid? Suggest(IEnumerable<string> titles, IReadOnlyCollection<LearnedProduct> learned)
    {
        if (learned.Count == 0)
            return null;

        var known = learned
            .Select(p => new { Normalized = AmazonText.NormalizeTitle(p.Title), Tokens = AmazonText.Tokens(p.Title), p.CategoryId })
            .ToList();
        var votes = new Dictionary<Guid, double>();

        foreach (var title in titles)
        {
            var normalized = AmazonText.NormalizeTitle(title);
            if (normalized.Length == 0)
                continue;

            var exact = known.Where(k => k.Normalized == normalized).ToList();
            if (exact.Count > 0)
            {
                foreach (var group in exact.GroupBy(k => k.CategoryId))
                    Vote(votes, group.Key, 1.0 * group.Count() / exact.Count);
                continue;
            }

            var tokens = AmazonText.Tokens(title);
            if (tokens.Count == 0)
                continue;

            var best = known
                .Select(k => new { k.CategoryId, Similarity = Similarity(tokens, k.Tokens) })
                .Where(x => x.Similarity >= MinSimilarity)
                .OrderByDescending(x => x.Similarity)
                .FirstOrDefault();
            if (best is not null)
                Vote(votes, best.CategoryId, best.Similarity);
        }

        return votes.Count == 0
            ? null
            : votes.OrderByDescending(v => v.Value).ThenBy(v => v.Key).First().Key;
    }

    private static void Vote(Dictionary<Guid, double> votes, Guid categoryId, double weight) =>
        votes[categoryId] = votes.GetValueOrDefault(categoryId) + weight;

    /// <summary>Shared words over all the words of the two titles (Jaccard).</summary>
    private static double Similarity(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0)
            return 0;

        var shared = a.Count(b.Contains);
        return (double)shared / (a.Count + b.Count - shared);
    }
}
