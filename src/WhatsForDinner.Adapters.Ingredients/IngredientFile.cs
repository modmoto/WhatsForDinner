using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Ingredients;

/// <summary>The seed file: one JSON object per line, one line per ingredient.</summary>
internal static class IngredientFile
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    private sealed record Line
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required IngredientKind Kind { get; init; }
        public required Aisle Aisle { get; init; }
        public required string[] Allergens { get; init; }
        public string[] Aliases { get; init; } = [];
        public bool Staple { get; init; }
        public bool Basic { get; init; }
        public string? Pack { get; init; }
        public decimal? GramsPerMl { get; init; }
        public decimal? GramsPerPiece { get; init; }
        public string? Substitute { get; init; }
        public string[] MixNames { get; init; } = [];
        public bool Rare { get; init; }
        public string[] Groups { get; init; } = [];
    }

    public static IngredientCatalogue ReadShipped()
    {
        return Read(Resource("ingredients.jsonl"), SpiceMixFile.Read(Resource("spice-mixes.md")));
    }

    private static string Resource(string name)
    {
        using var file = typeof(IngredientFile).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(file);
        return reader.ReadToEnd();
    }

    /// <exception cref="InvalidCatalogueException">Names every unreadable line, or else every broken rule.</exception>
    public static IngredientCatalogue Read(string text, IReadOnlyList<SpiceMixText>? mixes = null)
    {
        List<Line> lines = [];
        List<string> problems = [];
        foreach (var (index, line) in text.Split('\n').Index())
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var read = JsonSerializer.Deserialize<Line>(line, Json) ?? throw new JsonException("empty");
                ToIngredient(read, []);
                lines.Add(read);
            }
            catch (Exception e) when (e is JsonException or FormatException or DomainException)
            {
                problems.Add($"line {index + 1}: {e.Message}");
            }
        }

        if (problems.Count > 0) throw new InvalidCatalogueException(problems);
        var partsOf = PartsByMix(lines, mixes ?? []);
        return new IngredientCatalogue(lines.Select(l => ToIngredient(l, partsOf.GetValueOrDefault(l.Id) ?? [])));
    }

    /// <summary>By the id of the mix. What the file of the mixes names and nobody knows is kept as text.</summary>
    private static Dictionary<string, IReadOnlyList<MixPart>> PartsByMix(
        List<Line> lines, IReadOnlyList<SpiceMixText> mixes)
    {
        Dictionary<string, string> parts = [];
        // what a name means in a mix goes before the fresh product of the same name
        foreach (var line in lines.Where(l => l.Substitute is null))
            foreach (var name in line.Aliases.Prepend(line.Name)) parts.TryAdd(Key(name), line.Id);
        foreach (var line in lines)
            foreach (var name in line.MixNames) parts[Key(name)] = line.Id;

        Dictionary<string, IReadOnlyList<MixPart>> found = [];
        foreach (var line in lines.Where(l => l.Substitute is not null))
        {
            HashSet<string> names = [.. line.Aliases.Prepend(line.Name).Select(MixKey)];
            if (mixes.FirstOrDefault(m => m.Names.Any(n => names.Contains(MixKey(n)))) is not { } mix) continue;
            found[line.Id] =
            [
                .. mix.Parts.Select(p => new MixPart(p, parts.GetValueOrDefault(Key(p))))
                    .DistinctBy(p => p.IngredientId ?? p.Name),
            ];
        }

        return found;
    }

    private static string Key(string name) =>
        string.Concat(name.Where(char.IsLetterOrDigit)).ToLowerInvariant();

    private static string MixKey(string name) => Key(name).Replace("gewürzmischung", "");

    private static Ingredient ToIngredient(Line line, IReadOnlyList<MixPart> mix) => new(line.Id, line.Name)
    {
        Mix = mix,
        IsRare = line.Rare,
        Groups = line.Groups,
        Aliases = line.Aliases,
        Kind = line.Kind,
        Aisle = line.Aisle,
        Allergens = [.. line.Allergens.Select(ToAllergen)],
        IsStaple = line.Staple,
        IsBasic = line.Basic,
        Pack = line.Pack is null ? null : ToAmount(line.Pack),
        GramsPerMilliliter = line.GramsPerMl,
        GramsPerPiece = line.GramsPerPiece,
        SubstituteId = line.Substitute,
    };

    // the JSON converter reads "Milk, Eggs" as a single other allergen
    private static Allergen ToAllergen(string name) =>
        Enum.GetNames<Allergen>().Contains(name)
            ? Enum.Parse<Allergen>(name)
            : throw new FormatException($"'{name}' is not an allergen");

    private static Amount ToAmount(string pack) =>
        pack.Split(' ') is [var value, var unit]
        && decimal.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? new Amount(number, Unit.Of(unit))
            : throw new FormatException($"the pack '{pack}' is not written like '500 g'");
}
