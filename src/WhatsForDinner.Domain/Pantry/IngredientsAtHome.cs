namespace WhatsForDinner.Domain.Pantry;

/// <summary>Of how many ingredients of a recipe some is there; those that cannot be ticked off (null) do not count.</summary>
public sealed record IngredientsAtHome(int AtHome, int Total)
{
    public static IngredientsAtHome Of(IEnumerable<bool?> isAtHome)
    {
        var known = isAtHome.OfType<bool>().ToList();
        return new IngredientsAtHome(known.Count(has => has), known.Count);
    }
}
