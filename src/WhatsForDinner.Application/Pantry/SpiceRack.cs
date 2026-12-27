using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Pantry;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Pantry;

/// <summary>Id null: the catalogue does not know it.</summary>
public sealed record SpicePart(string? Id, string Name, bool IsAtHome);

/// <summary>A spice mix of HelloFresh. Parts: what it is mixed from, else what is bought instead.</summary>
public sealed record SpiceMix(string Id, string Name, int Uses, bool IsSubstitute, IReadOnlyList<SpicePart> Parts);

/// <summary>State null: not at home. Uses: recipes that take it, also as part of a mix.</summary>
public sealed record Spice(
    Ingredient Ingredient, int Uses, PantryState? State, Amount? Rest, bool IsUsedUp, bool? IsWantedBasic);

/// <summary>The most used first. Mixes that no recipe takes are left out.</summary>
public sealed record SpiceRack(IReadOnlyList<SpiceMix> Mixes, IReadOnlyList<Spice> Spices);

public sealed class GetSpiceRack(
    LoadPantry load, RecipeShelf shelf, IRecipeRepository recipes, IHouseholdRepository households)
{
    public async Task<SpiceRack> ExecuteAsync(Guid householdId, CancellationToken ct = default)
    {
        var pantry = await load.ExecuteAsync(householdId, ct);
        var catalogue = pantry.Catalogue;
        var unwanted = (await households.FindAsync(householdId, ct))!.UnwantedBasics;
        var named = (await shelf.SourceRecipesAsync(recipes, ct))
            .Select(r => r.Content.Ingredients.SelectMany(i => catalogue.Match(i.Name).Ingredients).Distinct().ToList())
            .ToList();
        var asNamed = named.SelectMany(of => of.Select(i => i.Id)).CountBy(id => id).ToDictionary();
        var asBought = named
            .SelectMany(of => of.SelectMany(catalogue.BoughtFor).Select(i => i.Id).Distinct())
            .CountBy(id => id).ToDictionary();

        bool IsAtHome(string id) => pantry.Find(id) is { } stock && stock.RestBefore(pantry.OpenWeeks[0]) > 0;

        SpiceMix Mix(Ingredient mix)
        {
            var isSubstitute = mix.Mix.Count == 0;
            IEnumerable<SpicePart> parts = isSubstitute
                ? [new SpicePart(catalogue.ToBuy(mix).Id, catalogue.ToBuy(mix).Name, IsAtHome(catalogue.ToBuy(mix).Id))]
                : catalogue.Mixture(mix.Name)
                    .Select(p => new SpicePart(p.IngredientId, p.Name, p.IngredientId is { } id && IsAtHome(id)));
            return new SpiceMix(mix.Id, mix.Name, asNamed.GetValueOrDefault(mix.Id), isSubstitute, [.. parts]);
        }

        Spice Single(Ingredient ingredient)
        {
            var stock = pantry.Find(ingredient.Id);
            var rest = stock is null ? 0 : stock.RestBefore(pantry.OpenWeeks[0]);
            var isEstimate = stock?.IsEstimateIn(pantry.OpenWeeks[0]) ?? false;
            return new Spice(ingredient, asBought.GetValueOrDefault(ingredient.Id),
                rest > 0 ? stock!.StateIn(pantry.OpenWeeks) : null,
                rest > 0 ? stock!.Readable(rest, isEstimate) : null, stock?.Item.IsEmpty ?? false,
                ingredient.IsBasic ? !unwanted.Contains(ingredient.Id) : null);
        }

        var spices = catalogue.All.Where(i => i.Aisle == Aisle.Spices).ToList();
        var byName = StringComparer.InvariantCultureIgnoreCase;
        bool IsMix(Ingredient i) => i.Mix.Count > 0 || i.SubstituteId is not null;
        return new SpiceRack(
            [.. spices.Where(IsMix).Select(Mix).Where(m => m.Uses > 0).OrderByDescending(m => m.Uses).ThenBy(m => m.Name, byName)],
            [.. spices.Where(i => !IsMix(i)).Select(Single).OrderByDescending(s => s.Uses).ThenBy(s => s.Ingredient.Name, byName)]);
    }
}
