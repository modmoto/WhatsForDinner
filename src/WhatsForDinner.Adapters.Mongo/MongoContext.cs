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
        Greetings = db.GetCollection<GreetingDoc>("greetings");
        Households = db.GetCollection<HouseholdDoc>("households");
    }

    public IMongoCollection<GreetingDoc> Greetings { get; }

    public IMongoCollection<HouseholdDoc> Households { get; }

    public async Task EnsureIndexesAsync()
    {
        await Greetings.Indexes.CreateManyAsync([
            new(Builders<GreetingDoc>.IndexKeys.Descending(d => d.CreatedAt)),
            new(Builders<GreetingDoc>.IndexKeys.Ascending(d => d.Name).Ascending(d => d.Source)),
        ]);
        // unique: a user belongs to one household only
        await Households.Indexes.CreateOneAsync(new CreateIndexModel<HouseholdDoc>(
            Builders<HouseholdDoc>.IndexKeys.Ascending(d => d.Members), new CreateIndexOptions { Unique = true }));
    }
}
