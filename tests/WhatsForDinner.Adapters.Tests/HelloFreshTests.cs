using System.Net;
using System.Text.Json;
using WhatsForDinner.Adapters.HelloFresh;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Adapters.Tests;

/// <summary>All pages here are made up, in HelloFresh's format.</summary>
public class HelloFreshTests
{
    private const string Page = "https://www.hellofresh.de/recipes/moon-soup-abc";

    private readonly FakeSite _site = new();

    private IRecipeSource Source => new HelloFreshRecipeSource(_site, TimeSpan.Zero);

    [Fact]
    public async Task Reads_the_dishes_of_a_week_once_each()
    {
        var dish = new { recipe = new { id = "abc", name = "Moon Soup ", websiteUrl = Page } };
        _site.Page("https://www.hellofresh.de/menus/2027-W02", new { activeWeek = "2027-W02", courses = new[] { dish, dish } });

        var menu = await Source.FetchMenuAsync(2027, 2, Ct);

        Assert.Equal(new MenuDish("abc", "Moon Soup", new Uri(Page)), Assert.Single(menu));
    }

    [Fact]
    public async Task Reads_which_dishes_are_new()
    {
        var dish = new { recipe = new { id = "abc", websiteUrl = Page, tags = new[] { new { type = "new" } } } };
        _site.Page("https://www.hellofresh.de/menus/2027-W02", new { activeWeek = "2027-W02", courses = new[] { dish } });

        Assert.True(Assert.Single(await Source.FetchMenuAsync(2027, 2, Ct)).IsNew);
    }

    [Fact]
    public async Task A_page_of_another_week_is_no_menu()
    {
        _site.Page(
            "https://www.hellofresh.de/menus/2027-W02",
            new { activeWeek = "2027-W01", courses = new[] { new { recipe = new { id = "abc", websiteUrl = Page } } } });

        Assert.Empty(await Source.FetchMenuAsync(2027, 2, Ct));
    }

    [Fact]
    public async Task A_page_without_data_is_an_error()
    {
        _site.Answers[Page] = () => new(HttpStatusCode.OK) { Content = new StringContent("<html></html>") };

        await Assert.ThrowsAsync<InvalidDataException>(() => Source.FetchRecipeAsync(new Uri(Page), Ct));
    }

    [Fact]
    public async Task Reads_a_recipe()
    {
        var recipe = await FetchAsync(new
        {
            id = "abc-de-DE",
            recipeId = "abc",
            name = "Moon Soup",
            headline = "with star dust",
            imagePath = "/image/moon.png",
            cardLink = "https://www.hellofresh.de/recipecards/card/moon.pdf",
            prepTime = "PT1H5M",
            totalTime = "PT0S",
            updatedAt = "2026-03-28T21:09:20.712Z",
            nutrition = new[] { new { unit = "kJ", amount = 2000.0 }, new { unit = "kcal", amount = 478.4 } },
            cuisines = new[] { new { name = "Lunar" } },
            recipeCollectionTags = new[] { new { name = "Soups" } },
            tags = new[]
            {
                new { type = "veggie", name = "Vegetarisch", displayLabel = true },
                new { type = "seo", name = "SEO", displayLabel = false },
            },
            steps = new[]
            {
                new
                {
                    index = 2,
                    instructionsHTML = "<p>Serve&nbsp;hot.</p>",
                    images = Array.Empty<object>(),
                },
                new
                {
                    index = 1,
                    instructionsHTML = "<p>Boil <span style=\"color: red\">water</span>.<br>Add salt &amp; dust.</p>\n<ul><li>Stir</li></ul>",
                    images = new object[] { new { path = "/abc/step-1a2b.jpg", caption = "Boil" } },
                },
            },
        });

        var content = recipe.Content;
        Assert.Equal("abc", recipe.RecipeId);
        Assert.Equal(new DateTimeOffset(2026, 3, 28, 21, 9, 20, 712, TimeSpan.Zero), recipe.UpdatedAt);
        Assert.Equal("Moon Soup", content.Name);
        Assert.Equal("with star dust", content.Headline);
        Assert.Equal(TimeSpan.FromMinutes(65), content.CookingTime);
        Assert.Equal(478, content.CaloriesPerServing);
        Assert.Equal(Diet.Vegetarian, content.Diet);
        Assert.Equal(["Lunar"], content.Cuisines);
        Assert.Equal(["Soups", "Vegetarisch"], content.Categories);
        Assert.Equal(
            [new RecipeStep("Boil water.\nAdd salt & dust.\nStir", "step-1.jpg", "Boil"), new RecipeStep("Serve hot.", null)],
            content.Steps);
        Assert.Equal(("picture.jpg", "card.pdf"), (content.Picture, content.Card));
        Assert.Equal(
            [
                new SourceFile("picture.jpg", new Uri("https://img.hellofresh.com/f_jpg,q_auto,w_1200/hellofresh_s3/image/moon.png")),
                new SourceFile("card.pdf", new Uri("https://www.hellofresh.de/recipecards/card/moon.pdf")),
                new SourceFile("step-1.jpg", new Uri("https://img.hellofresh.com/f_jpg,q_auto,w_800/hellofresh_s3/abc/step-1a2b.jpg")),
            ],
            recipe.Files);
    }

    [Fact]
    public async Task Ingredient_pictures_are_only_loaded_without_a_card()
    {
        object Recipe(string? cardLink) => new
        {
            recipeId = "abc", name = "Moon Soup", cardLink,
            ingredients = new[] { new { id = "i1", name = "Moon rice", imagePath = "/ingredient/i1.png" } },
        };

        var without = await FetchAsync(Recipe(null));
        Assert.Equal("ingredient-i1.png", Assert.Single(without.Content.Ingredients).Picture);
        Assert.Equal("ingredient-i1.png", Assert.Single(without.Files).Name);

        var with = await FetchAsync(Recipe("https://www.hellofresh.de/recipecards/card/moon.pdf"));
        Assert.Null(Assert.Single(with.Content.Ingredients).Picture);
    }

    [Fact]
    public async Task Almost_everything_can_be_missing()
    {
        var recipe = await FetchAsync(new
        {
            recipeId = "abc",
            name = "Moon Soup",
            prepTime = "PT0S",
            cardLink = "https://elsewhere.example/card.pdf",
        });

        Assert.Null(recipe.UpdatedAt);
        Assert.Null(recipe.Content.CookingTime);
        Assert.Null(recipe.Content.Card);
        Assert.Null(recipe.Content.Allergens);
        Assert.Null(recipe.Content.Diet);
        Assert.Empty(recipe.Content.Ingredients);
        Assert.Empty(recipe.Files);
    }

    [Fact]
    public async Task Reads_amounts_and_units()
    {
        string[] units = ["g", "ml", "Stück", "Esslöffel", "Teelöffel", "Packung", "Zweig", "Prise"];
        var recipe = await FetchAsync(new
        {
            recipeId = "abc",
            name = "Moon Soup",
            ingredients = units.Append("nach Geschmack").Append("zero").Append("none")
                .Select(u => new { id = u, name = u }),
            yields = new[]
            {
                new
                {
                    yields = 2,
                    ingredients = units.Select(u => new { id = u, unit = u, amount = (double?)0.30000001192092896 })
                        .Append(new { id = "nach Geschmack", unit = "nach Geschmack", amount = (double?)1 })
                        .Append(new { id = "zero", unit = "g", amount = (double?)0 })
                        .Append(new { id = "none", unit = "g", amount = (double?)null }),
                },
            },
        });

        var amounts = recipe.Content.Ingredients.ToDictionary(i => i.Name, i => i.For(2));

        Assert.All(units, u => Assert.Equal(0.3m, amounts[u]!.Value));
        Assert.Equal(
            [Unit.Gram, Unit.Milliliter, Unit.Piece, Unit.Tablespoon, Unit.Teaspoon, Unit.Pack, Unit.Sprig, Unit.Of("Prise")],
            units.Select(u => amounts[u]!.Unit));
        Assert.Null(amounts["nach Geschmack"]);
        Assert.Null(amounts["zero"]);
        Assert.Null(amounts["none"]);
    }

    [Fact]
    public async Task Reads_allergens_and_traces()
    {
        var allergens = await AllergensAsync(
            ("wheat", false), ("rye", false), ("almonds", false), ("traces-of-barley", true), ("milk", true),
            ("maycontaintracesofallergens", true));

        Assert.Equal([Allergen.Gluten, Allergen.Nuts], allergens!.Contained.Order());
        Assert.Equal([Allergen.Gluten, Allergen.Milk], allergens.Traces.Order());
        Assert.False(allergens.HasUnspecifiedTraces);
    }

    [Fact]
    public async Task A_warning_of_traces_can_name_none()
    {
        var allergens = await AllergensAsync(("maycontaintracesofallergens", true));

        Assert.True(allergens!.HasUnspecifiedTraces);
        Assert.Empty(allergens.Contained);
    }

    [Fact]
    public async Task An_empty_or_wholly_unknown_list_of_allergens_is_no_data()
    {
        Assert.Null(await AllergensAsync());
        Assert.Null(await AllergensAsync(("moon-dust", false)));
    }

    [Fact]
    public async Task An_unknown_allergen_keeps_the_known_ones_but_marks_them_incomplete()
    {
        var allergens = await AllergensAsync(("milk", false), ("moon-dust", false), ("traces-of-soy", true));

        Assert.True(allergens!.IsIncomplete);
        Assert.Equal([Allergen.Milk], allergens.Contained);
        Assert.Equal([Allergen.Soy], allergens.Traces);
    }

    [Theory]
    [InlineData("cashew_nuts", Allergen.Nuts)]
    [InlineData("pecan_nuts", Allergen.Nuts)]
    [InlineData("sulfur-dioxide-or-sulfite", Allergen.Sulphites)]
    [InlineData("crustaceans-non-is", Allergen.Crustaceans)]
    [InlineData("almonds-non-is", Allergen.Nuts)]
    [InlineData("traces-of-brazil_nuts", Allergen.Nuts)]
    [InlineData("cereals-containing-gluten", Allergen.Gluten)]
    [InlineData("gluten-containing-grains-barley-or-products", Allergen.Gluten)]
    [InlineData("milk-non-is", Allergen.Milk)]
    [InlineData("traces-of-egg-non-is", Allergen.Eggs)]
    [InlineData("sulfite", Allergen.Sulphites)]
    [InlineData("traces-of-sulfur-dioxide-and-sulfites", Allergen.Sulphites)]
    public async Task Knows_the_other_spellings(string type, Allergen expected)
    {
        var allergens = await AllergensAsync((type, false));

        Assert.False(allergens!.IsIncomplete);
        Assert.Equal([expected], allergens.Contained);
    }

    [Fact]
    public async Task Follows_a_redirect_to_the_recipe_that_answers()
    {
        _site.Redirect("https://www.hellofresh.de/recipes/old", "/recipes/moon-soup-abc");
        _site.Page(Page, new { recipe = new { recipeId = "abc", name = "Moon Soup" } });

        var recipe = await Source.FetchRecipeAsync(new Uri("https://www.hellofresh.de/recipes/old"), Ct);

        Assert.Equal("abc", recipe!.RecipeId);
    }

    [Fact]
    public async Task A_missing_page_or_one_that_is_no_recipe_is_nothing()
    {
        _site.Page("https://www.hellofresh.de/recipes", new { collection = "all" });

        Assert.Null(await Source.FetchRecipeAsync(new Uri("https://www.hellofresh.de/recipes"), Ct));
        Assert.Null(await Source.FetchRecipeAsync(new Uri(Page), Ct));
        Assert.Null(await Source.OpenFileAsync(new Uri("https://img.hellofresh.com/gone.jpg"), Ct));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task A_refusal_is_an_error_and_not_retried(HttpStatusCode status)
    {
        _site.Answers[Page] = () => new(status);

        await Assert.ThrowsAsync<SourceRefusedException>(() => Source.FetchRecipeAsync(new Uri(Page), Ct));

        Assert.Single(_site.Asked);
    }

    [Fact]
    public async Task Never_asks_another_server()
    {
        _site.Redirect(Page, "https://elsewhere.example/");

        await Assert.ThrowsAsync<InvalidDataException>(() => Source.FetchRecipeAsync(new Uri(Page), Ct));

        Assert.Single(_site.Asked);
    }

    [Fact]
    public async Task Waits_between_requests()
    {
        var interval = TimeSpan.FromMilliseconds(100);
        var source = new HelloFreshRecipeSource(_site, interval);
        var started = TimeProvider.System.GetTimestamp();

        await Task.WhenAll(source.FetchRecipeAsync(new Uri(Page), Ct), source.FetchRecipeAsync(new Uri(Page), Ct));

        // timers may fire a few milliseconds early
        Assert.True(TimeProvider.System.GetElapsedTime(started) > interval * 0.8);
    }

    [Fact]
    public async Task The_sitemap_lists_the_recipes_without_those_of_the_market()
    {
        const string id = "0123456789abcdef01234567";
        _site.Answers["https://www.hellofresh.de/sitemap_recipe_pages.xml"] = () => new(HttpStatusCode.OK)
        {
            Content = new StringContent($"""
                <urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
                  <url><loc>https://www.hellofresh.de/recipes/moon-soup-{id}</loc><lastmod>2026-01-02</lastmod></url>
                  <url><loc>https://www.hellofresh.de/recipes/market/moon-milk-{id}</loc></url>
                  <url><loc>https://elsewhere.test/recipes/star-soup-{id}</loc></url>
                  <url><loc>https://www.hellofresh.de/recipes/star-pie</loc></url>
                </urlset>
                """),
        };

        var listed = await Source.FetchArchiveAsync(Ct);

        Assert.Equal(
            [
                (new Uri($"https://www.hellofresh.de/recipes/moon-soup-{id}"), id, new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)),
                (new Uri("https://www.hellofresh.de/recipes/star-pie"), null, (DateTimeOffset?)null),
            ],
            listed.Select(r => (r.Page, r.RecipeId, r.ChangedAt)));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<SourceRecipe> FetchAsync(object recipe)
    {
        _site.Page(Page, new { recipe });
        return (await Source.FetchRecipeAsync(new Uri(Page), Ct))!;
    }

    private async Task<RecipeAllergens?> AllergensAsync(params (string Type, bool TracesOf)[] allergens) =>
        (await FetchAsync(new
        {
            recipeId = "abc",
            name = "Moon Soup",
            allergens = allergens.Select(a => new { type = a.Type, tracesOf = a.TracesOf }),
        })).Content.Allergens;

    private sealed class FakeSite : HttpMessageHandler
    {
        public Dictionary<string, Func<HttpResponseMessage>> Answers { get; } = [];
        public List<Uri> Asked { get; } = [];

        public void Page(string url, object payload)
        {
            var data = JsonSerializer.Serialize(new { props = new { pageProps = new { ssrPayload = payload } } });
            var html = $"""<html><script id="__NEXT_DATA__" type="application/json">{data}</script></html>""";
            Answers[url] = () => new(HttpStatusCode.OK) { Content = new StringContent(html) };
        }

        public void Redirect(string url, string to) => Answers[url] = () =>
            new(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri(to, UriKind.RelativeOrAbsolute) } };

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!);
            return Task.FromResult(Answers.TryGetValue(request.RequestUri!.AbsoluteUri, out var answer)
                ? answer()
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
