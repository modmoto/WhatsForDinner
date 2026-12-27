using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using MongoDB.Driver.Linq;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Mongo;

// older documents still name a PDF card
[BsonIgnoreExtraElements]
internal sealed class RecipeDoc
{
    public Guid Id { get; set; }

    /// <summary>Set for HelloFresh recipes, otherwise the household is.</summary>
    public string? SourceRecipeId { get; set; }

    public Guid? HouseholdId { get; set; }
    public string Name { get; set; } = "";
    public string? Headline { get; set; }
    public string? Picture { get; set; }
    public TimeSpan? CookingTime { get; set; }
    public int? CaloriesPerServing { get; set; }
    public List<IngredientDoc> Ingredients { get; set; } = [];
    public List<StepDoc> Steps { get; set; } = [];
    public List<string> Utensils { get; set; } = [];
    public List<NutrientDoc> Nutrition { get; set; } = [];
    public AllergensDoc? Allergens { get; set; }
    public Diet? Diet { get; set; }
    public List<string> Cuisines { get; set; } = [];
    public List<string> Categories { get; set; } = [];
    public DateTimeOffset? UpdatedAt { get; set; }
    public List<FileDoc> Files { get; set; } = [];
    public int ParserVersion { get; set; }
    public bool IsReplaced { get; set; }
}

internal sealed class IngredientDoc
{
    public string Name { get; set; } = "";
    public List<AmountDoc> Amounts { get; set; } = [];
    public string? Picture { get; set; }
}

internal sealed class NutrientDoc
{
    public string Name { get; set; } = "";

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Amount { get; set; }

    public string Unit { get; set; } = "";
}

internal sealed class AmountDoc
{
    public int Servings { get; set; }

    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Value { get; set; }

    public string Unit { get; set; } = "";
}

internal sealed class StepDoc
{
    public string Text { get; set; } = "";
    public string? Picture { get; set; }
    public string? Title { get; set; }
}

internal sealed class AllergensDoc
{
    public List<Allergen> Contained { get; set; } = [];
    public List<Allergen> Traces { get; set; } = [];
    public bool HasUnspecifiedTraces { get; set; }
    public bool IsIncomplete { get; set; }
}

internal sealed class FileDoc
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

internal sealed class RecipeRepository(MongoContext context) : IRecipeRepository
{
    public async Task<SyncedRecipe?> FindAsync(Guid id, CancellationToken ct = default) =>
        ToDomain(await context.Recipes.Find(d => d.Id == id).FirstOrDefaultAsync(ct));

    public async Task<IReadOnlyList<Recipe>> ListAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        var docs = await context.Recipes.Find(Builders<RecipeDoc>.Filter.In(d => d.Id, ids)).ToListAsync(ct);
        return [.. docs.Select(d => ToDomain(d)!.Recipe)];
    }

    public async Task<IReadOnlyList<Guid>> SourceIdsAsync(CancellationToken ct = default) =>
        await context.Recipes.Find(d => d.SourceRecipeId != null).Project(d => d.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Recipe>> BrowsableAsync(CancellationToken ct = default)
    {
        var filter = Builders<RecipeDoc>.Filter;
        var docs = await context.Recipes
            .Find(filter.Type(d => d.SourceRecipeId, BsonType.String)
                & filter.SizeGt(d => d.Ingredients, 0) & filter.SizeGt(d => d.Steps, 0)
                & filter.Ne(d => d.Picture, null))
            .Project<RecipeDoc>(Builders<RecipeDoc>.Projection.Exclude(d => d.Steps).Exclude(d => d.Files))
            .ToListAsync(ct);
        return [.. docs.Select(d => ToDomain(d)!.Recipe)];
    }

    public async Task<IReadOnlyList<Recipe>> OwnAsync(Guid householdId, CancellationToken ct = default)
    {
        var docs = await context.Recipes.Find(d => d.HouseholdId == householdId).ToListAsync(ct);
        return [.. docs.Select(d => ToDomain(d)!.Recipe)];
    }

    public async Task<SyncedRecipe?> FindBySourceAsync(string sourceRecipeId, CancellationToken ct = default) =>
        ToDomain(await context.Recipes.Find(d => d.SourceRecipeId == sourceRecipeId && d.IsReplaced != true).FirstOrDefaultAsync(ct));

    public async Task<IReadOnlyList<Guid>> OutdatedAsync(int parserVersion, CancellationToken ct = default)
    {
        var filter = Builders<RecipeDoc>.Filter;
        // "not at least" also finds documents without the field
        return await context.Recipes
            .Find(filter.Type(d => d.SourceRecipeId, BsonType.String)
                & filter.Ne(d => d.IsReplaced, true)
                & filter.Not(filter.Gte(d => d.ParserVersion, parserVersion)))
            .Project(d => d.Id)
            .ToListAsync(ct);
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default) =>
        context.Recipes.DeleteOneAsync(d => d.Id == id, ct);

    public async Task<bool> SaveAsync(SyncedRecipe recipe, CancellationToken ct = default)
    {
        var result = await context.Recipes.ReplaceOneAsync(
            d => d.Id == recipe.Recipe.Id, ToDoc(recipe), new ReplaceOptions { IsUpsert = true }, ct);
        return result.UpsertedId is not null || result.ModifiedCount > 0;
    }

    public async Task<IReadOnlyList<IngredientName>> IngredientNamesAsync(CancellationToken ct = default)
    {
        var names = await context.Recipes.AsQueryable()
            .Where(r => r.SourceRecipeId != null)
            .SelectMany(r => r.Ingredients, (r, i) => new { r.Id, i.Name })
            .Distinct() // a recipe can name an ingredient twice
            .GroupBy(x => x.Name)
            .Select(g => new { Name = g.Key, Recipes = g.Count() })
            .ToListAsync(ct);
        return [.. names.Select(n => new IngredientName(n.Name, n.Recipes))];
    }

    private static RecipeDoc ToDoc(SyncedRecipe synced)
    {
        var (recipe, content) = (synced.Recipe, synced.Recipe.Content);
        return new RecipeDoc
        {
            Id = recipe.Id,
            SourceRecipeId = (recipe.Source as HelloFreshSource)?.RecipeId,
            HouseholdId = (recipe.Source as HouseholdSource)?.HouseholdId,
            IsReplaced = recipe.Source is HelloFreshSource { IsReplaced: true },
            Name = content.Name,
            Headline = content.Headline,
            Picture = content.Picture,
            CookingTime = content.CookingTime,
            CaloriesPerServing = content.CaloriesPerServing,
            Ingredients =
            [
                .. content.Ingredients.Select(i => new IngredientDoc
                {
                    Name = i.Name,
                    Picture = i.Picture,
                    Amounts =
                    [
                        .. i.Amounts.Select(a => new AmountDoc
                            { Servings = a.Key, Value = a.Value.Value, Unit = a.Value.Unit.Code }),
                    ],
                }),
            ],
            Steps = [.. content.Steps.Select(s => new StepDoc { Text = s.Text, Picture = s.Picture, Title = s.Title })],
            Utensils = [.. content.Utensils],
            Nutrition = [.. content.Nutrition.Select(n => new NutrientDoc { Name = n.Name, Amount = n.Amount, Unit = n.Unit })],
            Allergens = content.Allergens is not { } allergens
                ? null
                : new AllergensDoc
                {
                    Contained = [.. allergens.Contained.Order()],
                    Traces = [.. allergens.Traces.Order()],
                    HasUnspecifiedTraces = allergens.HasUnspecifiedTraces,
                    IsIncomplete = allergens.IsIncomplete,
                },
            Diet = content.Diet,
            Cuisines = [.. content.Cuisines],
            Categories = [.. content.Categories],
            UpdatedAt = synced.UpdatedAt,
            Files = [.. synced.Files.Select(f => new FileDoc { Name = f.Name, Url = f.Url.AbsoluteUri })],
            ParserVersion = synced.ParserVersion,
        };
    }

    private static SyncedRecipe? ToDomain(RecipeDoc? d)
    {
        if (d is null) return null;

        RecipeSource source = d.SourceRecipeId is { } id
            ? new HelloFreshSource(id, d.IsReplaced)
            : new HouseholdSource(d.HouseholdId!.Value);
        var content = new RecipeContent(d.Name)
        {
            Headline = d.Headline,
            Picture = d.Picture,
            CookingTime = d.CookingTime,
            CaloriesPerServing = d.CaloriesPerServing,
            Ingredients =
            [
                .. d.Ingredients.Select(i => new RecipeIngredient(
                    i.Name, i.Amounts.ToDictionary(a => a.Servings, a => new Amount(a.Value, Unit.Of(a.Unit))), i.Picture)),
            ],
            Steps = [.. d.Steps.Select(s => new RecipeStep(s.Text, s.Picture, s.Title))],
            Utensils = d.Utensils,
            Nutrition = [.. d.Nutrition.Select(n => new Nutrient(n.Name, n.Amount, n.Unit))],
            Allergens = d.Allergens is { } a ? new(a.Contained, a.Traces, a.HasUnspecifiedTraces, a.IsIncomplete) : null,
            Diet = d.Diet,
            Cuisines = d.Cuisines,
            Categories = d.Categories,
        };
        return new SyncedRecipe(
            Recipe.Restore(d.Id, source, content), d.UpdatedAt,
            [.. d.Files.Select(f => new SourceFile(f.Name, new Uri(f.Url)))], d.ParserVersion);
    }
}
