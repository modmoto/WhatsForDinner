using System.Text;

namespace WhatsForDinner.Domain.Recipes;

/// <summary>
/// The ingredients behind a name of a recipe: several for "A/B", none if nothing is known. UnknownParts are the names
/// the catalogue lacks; as long as there are any, nothing may be concluded from the ingredients found.
/// </summary>
public sealed record IngredientMatch(IReadOnlyList<Ingredient> Ingredients, IReadOnlyList<string> UnknownParts)
{
    public bool IsComplete => UnknownParts.Count == 0;
}

public sealed class InvalidCatalogueException(IReadOnlyList<string> problems)
    : Exception(string.Join(Environment.NewLine, problems))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

/// <summary>All ingredients we know, and which one a recipe means by a name.</summary>
public sealed class IngredientCatalogue
{
    private readonly Dictionary<string, Ingredient> _byId = [];
    private readonly Dictionary<string, Ingredient> _byName = [];
    private readonly IReadOnlyDictionary<string, string> _merged = new Dictionary<string, string>();

    private IngredientCatalogue(IngredientCatalogue of, IReadOnlyDictionary<string, string> merges)
    {
        (_byId, _byName) = (of._byId, of._byName);
        _merged = merges.Where(m => _byId.ContainsKey(m.Key) && _byId.ContainsKey(m.Value)).ToDictionary();
        All = [.. of.All.Where(i => !_merged.ContainsKey(i.Id))];
    }

    private IngredientCatalogue(IngredientCatalogue of, IReadOnlySet<string> basics)
    {
        var added = of._byId.Values.Where(i => !i.IsBasic && basics.Contains(i.Id)).ToDictionary(i => i.Id, i => i.AsBasic());
        Ingredient Seen(Ingredient i) => added.GetValueOrDefault(i.Id, i);
        _byId = of._byId.ToDictionary(e => e.Key, e => Seen(e.Value));
        _byName = of._byName.ToDictionary(e => e.Key, e => Seen(e.Value));
        _merged = of._merged;
        All = [.. of.All.Select(Seen)];
    }

    /// <exception cref="InvalidCatalogueException">Names every problem, not only the first.</exception>
    public IngredientCatalogue(IEnumerable<Ingredient> ingredients)
    {
        All = [.. ingredients];
        List<string> problems = [];
        foreach (var ingredient in All)
        {
            if (!IsId(ingredient.Id))
                problems.Add($"'{ingredient.Id}' ({ingredient.Name}): an id has only a-z, 0-9 and single hyphens");
            if (!_byId.TryAdd(ingredient.Id, ingredient)) problems.Add($"'{ingredient.Id}': the id is used twice");
            foreach (var name in ingredient.Aliases.Prepend(ingredient.Name))
            {
                var key = KeyOf(name);
                if (key.Length == 0)
                    problems.Add($"'{ingredient.Id}': the name '{name}' has no letters");
                else if (!_byName.TryAdd(key, ingredient) && _byName[key] != ingredient)
                    problems.Add($"'{ingredient.Id}': the name '{name}' already belongs to '{_byName[key].Id}'");
            }
        }

        problems.AddRange(All.SelectMany(ProblemsOf));
        if (problems.Count > 0) throw new InvalidCatalogueException(problems);
    }

    public IReadOnlyList<Ingredient> All { get; }

    /// <summary>Null also for what is merged into another one.</summary>
    public Ingredient? Find(string id) => _merged.ContainsKey(id) ? null : _byId.GetValueOrDefault(id);

    /// <summary>As a household sees it that treats some ingredients as others.</summary>
    public IngredientCatalogue Merging(IReadOnlyDictionary<string, string> merges) => new(this, merges);

    /// <summary>As a household sees it that keeps more at home than the usual basics.</summary>
    public IngredientCatalogue WithBasics(IReadOnlySet<string> ids) => new(this, ids);

    private Ingredient Resolved(string id) => _byId[_merged.GetValueOrDefault(id, id)];

    /// <summary>What the shop sells for it: its substitute, or the ingredient itself.</summary>
    public Ingredient ToBuy(Ingredient ingredient) =>
        Resolved(ingredient.SubstituteId ?? ingredient.Id);

    /// <summary>What to buy for a name of a recipe, each once. Null: the catalogue does not know all of it.</summary>
    public IReadOnlyList<Ingredient>? ToBuy(string name) =>
        Match(name) is { IsComplete: true } match ? [.. match.Ingredients.SelectMany(BoughtFor).Distinct()] : null;

    /// <summary>The parts of a mix made at home, else what the shop sells for it.</summary>
    public IReadOnlyList<Ingredient> BoughtFor(Ingredient ingredient) => ingredient.IsMixed
        ? [.. ingredient.Mix.Select(p => p.IngredientId).OfType<string>().Select(Resolved)]
        : [ToBuy(ingredient)];

    /// <summary>
    /// What an ingredient of a recipe takes at home, a mix split into its parts. Null: the catalogue does not know all
    /// of it.
    /// </summary>
    public IReadOnlyList<Need>? Needed(ScaledIngredient needed) =>
        Match(needed.Name) is not { IsComplete: true } match ? null :
        [
            // nobody publishes the ratios of a mix, so its parts are to taste
            .. match.Ingredients.SelectMany(i => i.IsMixed
                    ? BoughtFor(i).Select(part => new Need(part, null))
                    : [new Need(ToBuy(i), needed.Amount)])
                .DistinctBy(n => n.Ingredient.Id),
        ];

    /// <summary>What to mix an ingredient of a recipe from; empty if it is no mix.</summary>
    public IReadOnlyList<MixPart> Mixture(string name) =>
    [
        .. Match(name).Ingredients.Where(i => i.IsMixed).SelectMany(i => i.Mix)
            .Select(p => p.IngredientId is { } id
                ? p with { IngredientId = Resolved(id).Id, Name = Resolved(id).Name }
                : p),
    ];

    /// <summary>What <see cref="IngredientFilter"/> looks for in a recipe: its ingredients and their groups.</summary>
    public IReadOnlyList<string> FilterKeys(RecipeContent recipe) =>
    [
        .. recipe.Ingredients.SelectMany(i => Match(i.Name).Ingredients)
            .SelectMany(i => i.Groups.Select(IngredientFilter.KeyOfGroup).Prepend(i.Id))
            .Distinct(),
    ];

    /// <summary>The groups first, then what a shop sells, each by name.</summary>
    public IReadOnlyList<FilterChoice> FilterChoices()
    {
        var byName = StringComparer.InvariantCultureIgnoreCase;
        return
        [
            .. All.SelectMany(i => i.Groups).Distinct().Order(byName)
                .Select(g => new FilterChoice(IngredientFilter.KeyOfGroup(g), g, [])),
            .. All.Where(i => i.Aisle != Aisle.NotBought).OrderBy(i => i.Name, byName)
                .Select(i => new FilterChoice(i.Id, i.Name, i.Aliases)),
        ];
    }

    /// <summary>The recipe's tag decides if it says enough, otherwise all ingredients have to be known and suit.</summary>
    public bool Suits(RecipeContent recipe, Diet diet) =>
        recipe.Diet == diet || recipe.Diet == Diet.Vegan
        || (recipe.Ingredients.Count > 0 && recipe.Ingredients.Select(i => Match(i.Name))
            .All(m => m.IsComplete && m.Ingredients.All(i => i.Suits(diet))));

    /// <summary>
    /// What the source declares and what the ingredients, and what is bought for them, are known to contain, because
    /// the source leaves out what it expects at home. Null: neither says anything.
    /// </summary>
    public RecipeAllergens? AllergensOf(RecipeContent recipe)
    {
        var declared = recipe.Allergens;
        List<Allergen> known =
        [
            .. recipe.Ingredients.SelectMany(i => Match(i.Name).Ingredients)
                .SelectMany(i => i.Allergens.Concat(BoughtFor(i).SelectMany(b => b.Allergens))),
        ];
        if (declared is null) return known.Count == 0 ? null : new(known, [], false);
        return new(declared.Contained.Concat(known), declared.Traces, declared.HasUnspecifiedTraces,
            declared.IsIncomplete);
    }

    /// <summary>The whole name comes first, so a product with a slash in its name can be one ingredient.</summary>
    public IngredientMatch Match(string name)
    {
        if (_byName.TryGetValue(KeyOf(name), out var whole)) return new([Resolved(whole.Id)], []);

        List<Ingredient> found = [];
        List<string> unknown = [];
        foreach (var part in name.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!_byName.TryGetValue(KeyOf(part), out var ingredient)) unknown.Add(part);
            else if (!found.Contains(Resolved(ingredient.Id))) found.Add(Resolved(ingredient.Id));
        }

        return found.Count + unknown.Count == 0 ? new([], [name]) : new(found, unknown);
    }

    private IEnumerable<string> ProblemsOf(Ingredient ingredient)
    {
        if (ingredient.IsStaple && ingredient.Pack is null)
            yield return $"'{ingredient.Id}': a staple needs a pack";
        if (ingredient.IsStaple && ingredient.Aisle == Aisle.NotBought)
            yield return $"'{ingredient.Id}': a staple is bought, so it needs another aisle";
        if (ingredient.IsBasic && (ingredient.Pack is null || ingredient.Aisle == Aisle.NotBought
                                                        || ingredient.SubstituteId is not null))
            yield return $"'{ingredient.Id}': a basic needs a pack and is sold in shops";
        if (ingredient.Pack is { } pack && pack.Unit != Unit.Gram && pack.Unit != Unit.Milliliter && pack.Unit != Unit.Piece)
            yield return $"'{ingredient.Id}': a pack is measured in g, ml or piece, not in '{pack.Unit}'";
        if (ingredient.IsRare && !ingredient.IsStaple)
            yield return $"'{ingredient.Id}': a rare ingredient has to be a staple";
        foreach (var part in ingredient.Mix.Where(p => p.IngredientId is not null))
        {
            if (Find(part.IngredientId!) is not { } found || found.IsMixed || found.SubstituteId is not null)
                yield return $"'{ingredient.Id}': the part '{part.IngredientId}' is nothing a shop sells";
        }

        if (ingredient.GramsPerMilliliter <= 0)
            yield return $"'{ingredient.Id}': gramsPerMl has to be more than 0";

        if (ingredient.GramsPerPiece <= 0)
            yield return $"'{ingredient.Id}': gramsPerPiece has to be more than 0";

        if (ingredient.SubstituteId is not { } id) yield break;
        if (Find(id) is not { } substitute)
        {
            yield return $"'{ingredient.Id}': there is no substitute '{id}'";
            yield break;
        }

        if (substitute.SubstituteId is not null || substitute.Aisle == Aisle.NotBought)
            yield return $"'{ingredient.Id}': the substitute '{id}' is nothing a shop sells itself";
        if (Enum.GetValues<Diet>().Any(diet => ingredient.Suits(diet) && !substitute.Suits(diet)))
            yield return $"'{ingredient.Id}': the substitute '{id}' suits fewer diets";
    }

    private static bool IsId(string id) =>
        id.Length > 0 && id.Split('-').All(part => part.Length > 0 && part.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9'));

    /// <summary>Case, punctuation and spacing make no difference: "Petersilie, glatt" is "petersilie glatt".</summary>
    internal static string KeyOf(string name)
    {
        var key = new StringBuilder(name.Length);
        foreach (var c in name.Normalize(NormalizationForm.FormC))
        {
            if (char.IsLetterOrDigit(c)) key.Append(char.ToLowerInvariant(c));
            else if (key.Length > 0 && key[^1] != ' ') key.Append(' ');
        }

        return key.ToString().TrimEnd();
    }
}
