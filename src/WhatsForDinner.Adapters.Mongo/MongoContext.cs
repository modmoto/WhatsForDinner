using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace WhatsForDinner.Adapters.Mongo;

public sealed class MongoOptions
{
    public string ConnectionString { get; set; } = "mongodb://localhost:27017";
    public string Database { get; set; } = "whatsfordinner";
}

internal sealed class MongoContext
{
    static MongoContext() => BsonSerializer.TryRegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

    public MongoContext(MongoOptions options)
    {
        var db = new MongoClient(options.ConnectionString).GetDatabase(options.Database);
        Recipes = db.GetCollection<RecipeDoc>("recipes");
        WeekMenus = db.GetCollection<WeekMenuDoc>("weekMenus");
        SyncRuns = db.GetCollection<SyncRunDoc>("syncRuns");
        Households = db.GetCollection<HouseholdDoc>("households");
        WeekPlans = db.GetCollection<WeekPlanDoc>("weekPlans");
        ShoppingTicks = db.GetCollection<ShoppingTickDoc>("shoppingTicks");
        RecipeRecords = db.GetCollection<RecipeRecordDoc>("recipeRecords");
        PantryItems = db.GetCollection<PantryItemDoc>("pantryItems");
        ArchiveSyncs = db.GetCollection<ArchiveSyncDoc>("archiveSync");
        ArchivePages = db.GetCollection<ArchivePageDoc>("archivePages");
        PushSubscriptions = db.GetCollection<PushSubscriptionDoc>("pushSubscriptions");
        SeenWeeks = db.GetCollection<SeenWeekDoc>("seenWeeks");
        Trials = db.GetCollection<TrialDoc>("trials");
        Offers = db.GetCollection<OfferDoc>("offers");
        PriceRuns = db.GetCollection<PriceRunDoc>("priceRuns");
    }

    public IMongoCollection<RecipeDoc> Recipes { get; }

    public IMongoCollection<WeekMenuDoc> WeekMenus { get; }

    public IMongoCollection<SyncRunDoc> SyncRuns { get; }

    public IMongoCollection<HouseholdDoc> Households { get; }

    public IMongoCollection<WeekPlanDoc> WeekPlans { get; }

    public IMongoCollection<ShoppingTickDoc> ShoppingTicks { get; }


    public IMongoCollection<RecipeRecordDoc> RecipeRecords { get; }

    public IMongoCollection<PantryItemDoc> PantryItems { get; }

    public IMongoCollection<ArchiveSyncDoc> ArchiveSyncs { get; }

    public IMongoCollection<ArchivePageDoc> ArchivePages { get; }

    public IMongoCollection<PushSubscriptionDoc> PushSubscriptions { get; }

    public IMongoCollection<SeenWeekDoc> SeenWeeks { get; }

    public IMongoCollection<TrialDoc> Trials { get; }

    public IMongoCollection<OfferDoc> Offers { get; }

    public IMongoCollection<PriceRunDoc> PriceRuns { get; }

    public async Task EnsureIndexesAsync()
    {
        // unique: a recipe of the source is stored once; own recipes have no such id
        await Recipes.Indexes.CreateOneAsync(new CreateIndexModel<RecipeDoc>(
            Builders<RecipeDoc>.IndexKeys.Ascending(d => d.SourceRecipeId),
            new CreateIndexOptions<RecipeDoc>
            {
                Unique = true,
                PartialFilterExpression = Builders<RecipeDoc>.Filter.Type(d => d.SourceRecipeId, BsonType.String),
            }));
        await ArchivePages.Indexes.CreateOneAsync(new CreateIndexModel<ArchivePageDoc>(
            Builders<ArchivePageDoc>.IndexKeys.Ascending(d => d.State).Descending(d => d.ChangedAt).Ascending(d => d.Id)));
        await Recipes.Indexes.CreateOneAsync(new CreateIndexModel<RecipeDoc>(
            Builders<RecipeDoc>.IndexKeys.Ascending(d => d.HouseholdId)));
        // unique: a user belongs to one household only
        await Households.Indexes.CreateOneAsync(new CreateIndexModel<HouseholdDoc>(
            Builders<HouseholdDoc>.IndexKeys.Ascending(d => d.Members), new CreateIndexOptions { Unique = true }));
        await RecipeRecords.Indexes.CreateOneAsync(new CreateIndexModel<RecipeRecordDoc>(
            Builders<RecipeRecordDoc>.IndexKeys.Ascending(d => d.HouseholdId)));
        await PantryItems.Indexes.CreateOneAsync(new CreateIndexModel<PantryItemDoc>(
            Builders<PantryItemDoc>.IndexKeys.Ascending(d => d.HouseholdId)));
        await WeekPlans.Indexes.CreateOneAsync(new CreateIndexModel<WeekPlanDoc>(
            Builders<WeekPlanDoc>.IndexKeys.Ascending(d => d.HouseholdId).Descending(d => d.Year).Descending(d => d.Week)));
        await Offers.Indexes.CreateOneAsync(
            new CreateIndexModel<OfferDoc>(Builders<OfferDoc>.IndexKeys.Ascending(d => d.Key)));
        await ShoppingTicks.Indexes.CreateOneAsync(new CreateIndexModel<ShoppingTickDoc>(
            Builders<ShoppingTickDoc>.IndexKeys.Ascending(d => d.HouseholdId).Ascending(d => d.Year).Ascending(d => d.Week)));
    }
}
