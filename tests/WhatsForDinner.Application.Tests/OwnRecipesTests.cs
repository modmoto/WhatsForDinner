using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Application.Tests;

public class OwnRecipesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0];

    private static readonly OwnRecipeDraft Stew =
        new("Our stew", null, 2, null, null, null, [new("Salz", null, null)], ["Cook."], null);

    private readonly InMemoryRecipeRepository _recipes = new();
    private readonly InMemoryRecipeFiles _files = new();
    private readonly Guid _us = Guid.NewGuid();

    private OwnRecipes Own => new(_recipes, _files, FakePrinter.Pdfs(_files));

    [Fact]
    public async Task Only_the_own_household_sees_changes_and_deletes_it()
    {
        var id = await Own.CreateAsync(_us, Stew, Ct);
        var them = Guid.NewGuid();

        Assert.Empty(await Own.ListAsync(them, Ct));
        Assert.Null(await Own.FindAsync(them, id, Ct));
        Assert.False(await Own.ChangeAsync(them, id, Stew, Ct));
        Assert.False(await Own.SavePhotoAsync(them, id, new MemoryStream(Jpeg), Ct));
        Assert.False(await Own.DeleteAsync(them, id, Ct));
        Assert.Single(await Own.ListAsync(_us, Ct));
        Assert.Empty(await _recipes.IngredientNamesAsync(Ct));
    }

    [Fact]
    public async Task A_new_photo_replaces_the_old_one_and_stays_when_the_recipe_changes()
    {
        var id = await Own.CreateAsync(_us, Stew, Ct);
        await Own.SavePhotoAsync(_us, id, new MemoryStream(Jpeg), Ct);
        var first = (await Own.FindAsync(_us, id, Ct))!.Content.Picture;

        await Own.SavePhotoAsync(_us, id, new MemoryStream(Jpeg), Ct);
        await Own.ChangeAsync(_us, id, Stew with { Name = "Better stew" }, Ct);

        var recipe = (await Own.FindAsync(_us, id, Ct))!;
        Assert.NotEqual(first, recipe.Content.Picture);
        Assert.Equal((id, recipe.Content.Picture!), Assert.Single(_files.All, f => f.Item2 != RecipePdfs.FileName));
        Assert.Equal("Better stew", recipe.Content.Name);
    }

    [Fact]
    public async Task Refuses_a_photo_that_is_too_large_or_no_photo()
    {
        var id = await Own.CreateAsync(_us, Stew, Ct);
        var large = new byte[Photo.MaxBytes + 1];
        Jpeg.CopyTo(large, 0);

        var tooLarge = await Assert.ThrowsAsync<DomainException>(
            () => Own.SavePhotoAsync(_us, id, new MemoryStream(large), Ct));
        var noPhoto = await Assert.ThrowsAsync<DomainException>(
            () => Own.SavePhotoAsync(_us, id, new MemoryStream([1, 2, 3]), Ct));

        Assert.Equal((DomainError.PhotoTooLarge, DomainError.PhotoTypeNotAllowed), (tooLarge.Error, noPhoto.Error));
        Assert.DoesNotContain(_files.All, f => f.Item2 != RecipePdfs.FileName);
    }

    [Fact]
    public async Task Deleting_removes_the_photo_too()
    {
        var id = await Own.CreateAsync(_us, Stew, Ct);
        await Own.SavePhotoAsync(_us, id, new MemoryStream(Jpeg), Ct);

        Assert.True(await Own.DeleteAsync(_us, id, Ct));

        Assert.Empty(_recipes.All);
        Assert.DoesNotContain(_files.All, f => f.Item2 != RecipePdfs.FileName);
    }
}
