using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Tests;

public class OwnRecipeTests
{
    private static readonly OwnRecipeDraft Stew = new(" Our stew ", " ", 4, 30, null, null,
        [new("Karotte", 400, "g"), new("Salz", null, null), new(" ", null, "g")], ["Cook.", " "], null);

    [Fact]
    public void Becomes_a_recipe_with_amounts_for_the_given_servings()
    {
        var content = Stew.ToContent("p.jpg");

        Assert.Equal(("Our stew", null, true), (content.Name, content.Headline, content.IsComplete));
        Assert.Equal(["Karotte", "Salz"], content.Ingredients.Select(i => i.Name));
        Assert.Equal(new Amount(200, Unit.Gram), content.Ingredients[0].For(2));
        Assert.Single(content.Steps);
        Assert.Null(content.Allergens);
    }

    [Fact]
    public void Can_be_changed_again()
    {
        var draft = OwnRecipeDraft.Of((Stew with { Allergens = [Allergen.Celery] }).ToContent(null));

        Assert.Equal((4, 30, new OwnIngredient("Karotte", 400, "g")), (draft.Servings, draft.Minutes, draft.Ingredients[0]));
        Assert.Equal([Allergen.Celery], draft.Allergens);
    }

    [Fact]
    public void Says_what_is_wrong()
    {
        AssertError(DomainError.RecipeNameMissing, Stew with { Name = " " });
        AssertError(DomainError.TextTooLong, Stew with { Name = new string('a', OwnRecipeDraft.MaxNameLength + 1) });
        AssertError(DomainError.ServingsOutOfRange, Stew with { Servings = 0 });
        AssertError(DomainError.CookingTimeOutOfRange, Stew with { Minutes = 0 });
        AssertError(DomainError.CaloriesOutOfRange, Stew with { Calories = -1 });
        AssertError(DomainError.UnitUnknown, Stew with { Ingredients = [new("Karotte", 1, "bucket")] });
        AssertError(DomainError.AmountNotPositive, Stew with { Ingredients = [new("Karotte", 0, "g")] });
        AssertError(DomainError.IngredientNameMissing, Stew with { Ingredients = [new("", 1, "g")] });
        AssertError(DomainError.TooManyEntries,
            Stew with { Steps = [.. Enumerable.Repeat("Cook.", OwnRecipeDraft.MaxSteps + 1)] });
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "jpg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "png")]
    [InlineData(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F', 0, 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P' }, "webp")]
    public void Knows_a_photo_by_its_content(byte[] content, string extension) =>
        Assert.Equal(extension, Photo.ExtensionOf(content));

    [Fact]
    public void Refuses_other_and_too_large_files()
    {
        Assert.Equal(DomainError.PhotoTypeNotAllowed,
            Assert.Throws<DomainException>(() => Photo.ExtensionOf("<svg></svg>"u8)).Error);
        Assert.Equal(DomainError.PhotoTooLarge,
            Assert.Throws<DomainException>(() => Photo.ExtensionOf(new byte[Photo.MaxBytes + 1])).Error);
    }

    private static void AssertError(DomainError error, OwnRecipeDraft draft) =>
        Assert.Equal(error, Assert.Throws<DomainException>(() => draft.ToContent(null)).Error);
}
