using MongoDB.Driver;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Households;

namespace WhatsForDinner.Adapters.Mongo;

internal sealed class RecipeRecordDoc
{
    /// <summary>Household and recipe, so there is one record for both.</summary>
    public string Id { get; set; } = "";

    public Guid HouseholdId { get; set; }
    public Guid RecipeId { get; set; }
    public int? Rating { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsBlocked { get; set; }
}

internal sealed class RecipeRecordRepository(MongoContext context) : IRecipeRecordRepository
{
    public async Task<IReadOnlyList<RecipeRecord>> ListAsync(Guid householdId, CancellationToken ct = default) =>
    [
        .. (await context.RecipeRecords.Find(d => d.HouseholdId == householdId).ToListAsync(ct))
            .Select(d => new RecipeRecord(d.HouseholdId, d.RecipeId)
            {
                Rating = d.Rating, IsFavorite = d.IsFavorite, IsBlocked = d.IsBlocked,
            }),
    ];

    public Task SaveAsync(RecipeRecord record, CancellationToken ct = default)
    {
        var doc = new RecipeRecordDoc
        {
            Id = $"{record.HouseholdId:N}/{record.RecipeId:N}",
            HouseholdId = record.HouseholdId,
            RecipeId = record.RecipeId,
            Rating = record.Rating,
            IsFavorite = record.IsFavorite,
            IsBlocked = record.IsBlocked,
        };
        return context.RecipeRecords.ReplaceOneAsync(
            d => d.Id == doc.Id, doc, new ReplaceOptions { IsUpsert = true }, ct);
    }
}
