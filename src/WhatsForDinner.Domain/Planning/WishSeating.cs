namespace WhatsForDinner.Domain.Planning;

/// <summary>
/// Gives every wish a dish of its own. A dish that fulfils several wishes moves to another one if that lets more
/// wishes come true.
/// </summary>
internal sealed class WishSeating
{
    private readonly IReadOnlyList<Candidate> _candidates;
    private readonly IReadOnlyList<DishWish> _wishes;
    private readonly int _dishesPerWeek;
    private readonly SortedDictionary<int, Candidate> _dishByWish = [];

    public WishSeating(IReadOnlyList<Candidate> candidates, IReadOnlyList<DishWish> wishes, int dishesPerWeek)
    {
        (_candidates, _wishes, _dishesPerWeek) = (candidates, wishes, dishesPerWeek);
        for (var wish = 0; wish < wishes.Count && _dishByWish.Count < dishesPerWeek; wish++) TrySeat(wish, []);
    }

    public IEnumerable<Candidate> Dishes => _dishByWish.Values;

    public IReadOnlyList<DishWish> Unfilled => [.. _wishes.Where((_, i) => !_dishByWish.ContainsKey(i))];

    private bool TrySeat(int wish, HashSet<Candidate> tried)
    {
        List<Candidate> fitting = [.. _candidates.Where(c => c.Fulfils(_wishes[wish]))];
        if (Variety.BestPick(fitting.Except(_dishByWish.Values), _dishByWish.Values, _dishesPerWeek) is { } free)
        {
            _dishByWish[wish] = free;
            return true;
        }

        foreach (var taken in fitting.Where(tried.Add))
        {
            if (!TrySeat(_dishByWish.First(d => d.Value == taken).Key, tried)) continue;
            _dishByWish[wish] = taken;
            return true;
        }

        return false;
    }
}
