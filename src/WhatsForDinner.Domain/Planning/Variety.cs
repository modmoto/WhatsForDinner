namespace WhatsForDinner.Domain.Planning;

/// <summary>At most a quarter of the dishes of a week, rounded up, share a trait. Candidates come best first.</summary>
internal static class Variety
{
    /// <summary>Variety goes before score, but is no reason to cook the same again.</summary>
    public static Candidate? BestPick(
        IEnumerable<Candidate> candidates, IReadOnlyCollection<Candidate> picked, int dishesPerWeek)
    {
        var counts = CountsOf(picked);
        return candidates.OrderBy(c => c.IsRecentlyCooked)
            .ThenBy(c => LimitsBroken(c, counts, dishesPerWeek)).FirstOrDefault();
    }

    /// <summary>By score; equally good ones are mixed so that every few in a row are as varied as a week.</summary>
    public static IEnumerable<Candidate> ByScore(IEnumerable<Candidate> candidates, int dishesPerWeek)
    {
        List<Candidate> row = [];
        foreach (var equal in candidates.GroupBy(c => (c.Score, c.StaplesAtHome)))
        {
            List<Candidate> left = [.. equal];
            while (left.Count > 0)
            {
                var counts = CountsOf(row);
                var next = left.MinBy(c => LimitsBroken(c, counts, dishesPerWeek))!;
                left.Remove(next);
                row.Add(next);
                if (row.Count == dishesPerWeek) row.Clear();
                yield return next;
            }
        }
    }

    private static Dictionary<string, int> CountsOf(IEnumerable<Candidate> dishes) =>
        dishes.SelectMany(d => d.Traits).CountBy(t => t).ToDictionary();

    private static int LimitsBroken(Candidate candidate, Dictionary<string, int> counts, int dishesPerWeek) =>
        candidate.Traits.Count(t => counts.GetValueOrDefault(t) >= (dishesPerWeek + 3) / 4);
}
