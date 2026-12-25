using System.Security.Cryptography;
using System.Text;
using WhatsForDinner.Domain.Common;
using WhatsForDinner.Domain.Households;
using WhatsForDinner.Domain.Recipes;

namespace WhatsForDinner.Domain.Planning;

/// <summary>IsChosen: the household touched it, so it stays when the plan is computed again.</summary>
public sealed record PlannedDish(Guid RecipeId, int Servings)
{
    public bool IsChosen { get; init; }
    public bool IsSkipped { get; init; }
}

/// <summary>What a household cooks in a week, and what it can choose from.</summary>
public sealed class WeekPlan
{
    private const DayOfWeek NextWeekOpens = DayOfWeek.Thursday;

    private WeekPlan(Guid householdId, IsoWeek week) => (HouseholdId, Week) = (householdId, week);

    public Guid HouseholdId { get; }
    public IsoWeek Week { get; }

    public IReadOnlyList<DishWish> Mix { get; private set; } = [];

    /// <summary>False: the plan follows the general mix of the household.</summary>
    public bool HasOwnMix { get; private set; }

    /// <summary>Recipe ids in the order to show, the dishes picked by the app at the start.</summary>
    public IReadOnlyList<Guid> Proposals { get; private set; } = [];

    /// <summary>Picked to be cooked.</summary>
    public IReadOnlyList<PlannedDish> Dishes { get; private set; } = [];

    /// <summary>Wishes of the mix no proposal could fulfil.</summary>
    public IReadOnlyList<DishWish> UnfilledWishes { get; private set; } = [];

    /// <summary>Fingerprint of what the proposals were computed from.</summary>
    public string Basis { get; private set; } = "";

    /// <summary>The weeks that can be planned: this one and, from Thursday, the next.</summary>
    public static IReadOnlyList<IsoWeek> OpenWeeks(DateTimeOffset now)
    {
        var week = IsoWeek.Of(now);
        // Sunday is the last day of an ISO week, but the first of DayOfWeek
        var day = IsoWeek.LocalTime(now).DayOfWeek;
        return day >= NextWeekOpens || day == DayOfWeek.Sunday ? [week, week.Next()] : [week];
    }

    /// <summary>A new plan with the dishes already picked, so a week nobody touches is complete.</summary>
    public static WeekPlan Create(ProposalRequest request, IReadOnlyList<WeekPlan>? earlier = null)
    {
        var plan = new WeekPlan(request.Household.Id, request.Week);
        plan.Refresh(request, earlier);
        return plan;
    }

    /// <summary>For the persistence adapter.</summary>
    public static WeekPlan Restore(Guid householdId, IsoWeek week, IReadOnlyList<DishWish> mix, bool hasOwnMix,
        IReadOnlyList<Guid> proposals, IReadOnlyList<PlannedDish> dishes, IReadOnlyList<DishWish> unfilledWishes,
        string basis) => new(householdId, week)
    {
        Mix = mix, HasOwnMix = hasOwnMix, Proposals = proposals, Dishes = dishes, UnfilledWishes = unfilledWishes,
        Basis = basis,
    };

    /// <summary>
    /// Computes the proposals again if the settings, the mix, the menu, what may be proposed or the dishes of earlier
    /// weeks have changed. Chosen dishes stay in their places as long as they may be proposed. Every dish is cooked for
    /// the household's servings. False: nothing changed.
    /// </summary>
    public bool Refresh(ProposalRequest request, IReadOnlyList<WeekPlan>? earlier = null)
    {
        List<WeekPlan> before = [.. (earlier ?? []).Where(p => Week.WeeksSince(p.Week) > 0)
            .OrderByDescending(p => Week.WeeksSince(p.Week))];
        request = request with
        {
            Mix = HasOwnMix ? Mix : request.Household.Settings.Mix,
            History = HistoryAfter(request.History, before),
        };
        var basis = BasisOf(request, before);
        var servings = request.Household.Settings.DefaultServings;
        if (basis == Basis)
        {
            // plans stored while a dish could have servings of its own
            if (Dishes.All(d => d.Servings == servings)) return false;
            Dishes = [.. Dishes.Select(d => d with { Servings = servings })];
            return true;
        }

        var chosen = Dishes.Where(d => d.IsChosen).ToList();
        var proposals = Planning.Proposals.For(request with { Kept = [.. chosen.Select(d => d.RecipeId)] });
        var picked = proposals.Picked.Select(r => r.Id).ToHashSet();
        List<PlannedDish> kept = [.. chosen.Where(d => picked.Contains(d.RecipeId))];
        List<PlannedDish> dishes =
        [
            .. proposals.Picked.Where(r => kept.All(d => d.RecipeId != r.Id)).Select(r => new PlannedDish(r.Id, servings)),
        ];
        foreach (var dish in kept) dishes.Insert(Math.Min(Dishes.Index().First(d => d.Item == dish).Index, dishes.Count),
            dish with { Servings = servings });

        Mix = [.. request.Mix];
        Proposals = [.. proposals.Picked.Concat(proposals.Others).Select(r => r.Id)];
        Dishes = dishes;
        UnfilledWishes = proposals.UnfilledWishes;
        Basis = basis;
        return true;
    }

    /// <summary>Null: the general mix of the household again.</summary>
    public void Change(IReadOnlyList<DishWish>? mix, ProposalRequest request, IReadOnlyList<WeekPlan>? earlier = null)
    {
        HasOwnMix = mix is not null;
        if (mix is not null) Mix = DishWishes.Checked(mix);
        Refresh(request, earlier);
    }

    /// <summary>
    /// Plans a dish the household chose. It takes the place of InsteadOf, else a removed dish, a free place or the last
    /// dish only the app picked: the first ones fulfil the wishes.
    /// </summary>
    public void Add(Recipe recipe, ProposalRequest request, Guid? insteadOf = null)
    {
        if (Dishes.FirstOrDefault(d => d.RecipeId == recipe.Id) is { } planned)
        {
            Replace(planned, planned with { IsChosen = true, IsSkipped = false });
            return;
        }

        if (!request.Household.DietProfile.Allows(recipe.Content, request.Catalogue))
            throw new DomainException(DomainError.RecipeNotAllowed);

        var settings = request.Household.Settings;
        var old = insteadOf is { } id ? DishOf(id) : Dishes.FirstOrDefault(d => d.IsSkipped);
        if (old is null && Dishes.Count < settings.DishesPerWeek)
        {
            Dishes = [.. Dishes, new PlannedDish(recipe.Id, settings.DefaultServings) { IsChosen = true }];
            return;
        }

        old ??= Dishes.LastOrDefault(d => !d.IsChosen) ?? throw new DomainException(DomainError.WeekFull);
        Replace(old, new PlannedDish(recipe.Id, settings.DefaultServings) { IsChosen = true });
    }

    /// <summary>A skipped dish does not count as cooked.</summary>
    public void Skip(Guid recipeId, bool isSkipped)
    {
        var dish = DishOf(recipeId);
        Replace(dish, dish with { IsSkipped = isSkipped, IsChosen = true });
    }

    /// <summary>Keeps a dish of the week in place. False: it is none, or chosen already.</summary>
    public bool Choose(Guid recipeId)
    {
        if (Dishes.FirstOrDefault(d => d.RecipeId == recipeId && !d.IsChosen) is not { } dish) return false;
        Replace(dish, dish with { IsChosen = true });
        return true;
    }

    /// <summary>Gives up dishes, also chosen ones; the next refresh fills their places. False: none was planned.</summary>
    public bool Drop(IReadOnlyCollection<Guid> recipeIds)
    {
        if (!Dishes.Any(d => recipeIds.Contains(d.RecipeId))) return false;
        Dishes = [.. Dishes.Where(d => !recipeIds.Contains(d.RecipeId))];
        Basis = "";
        return true;
    }

    /// <summary>Once shopping has started, every dish counts as chosen. False: they all did already.</summary>
    public bool ChooseAll()
    {
        if (Dishes.All(d => d.IsChosen)) return false;
        Dishes = [.. Dishes.Select(d => d with { IsChosen = true })];
        return true;
    }

    private PlannedDish DishOf(Guid recipeId) =>
        Dishes.FirstOrDefault(d => d.RecipeId == recipeId) ?? throw new DomainException(DomainError.DishNotPlanned);

    private void Replace(PlannedDish old, PlannedDish dish) => Dishes = [.. Dishes.Select(d => d == old ? dish : d)];

    /// <summary>What is known of the recipes, updated by the plans of earlier weeks, the oldest first.</summary>
    private static Dictionary<Guid, RecipeHistory> HistoryAfter(
        IReadOnlyDictionary<Guid, RecipeHistory> known, IEnumerable<WeekPlan> earlier)
    {
        var history = known.ToDictionary();
        foreach (var plan in earlier)
        {
            // proposed as a dish: picked by the app at the start or by the household, not merely offered
            foreach (var id in plan.Proposals.Take(plan.Dishes.Count).Concat(plan.Dishes.Select(d => d.RecipeId)))
                history[id] = history.GetValueOrDefault(id, RecipeHistory.None) with { LastProposed = plan.Week };
            foreach (var dish in plan.Dishes.Where(d => !d.IsSkipped))
                history[dish.RecipeId] =
                    history.GetValueOrDefault(dish.RecipeId, RecipeHistory.None) with { LastCooked = plan.Week };
        }

        return history;
    }

    private static string BasisOf(ProposalRequest request, IEnumerable<WeekPlan> earlier)
    {
        var settings = request.Household.Settings;
        var text = string.Join('\n',
            $"{settings.DishesPerWeek} {settings.DefaultServings} {settings.ProposalCount}",
            string.Join(' ', request.Mix),
            $"{request.Menu?.Entries.Count} {string.Join(' ', request.Menu?.Entries.Select(e => e.RecipeId) ?? [])}",
            string.Join(' ', Planning.Proposals.SuitableFor(request).Order()),
            // skipping one later must not shuffle a week that is already planned
            string.Join(' ', earlier.SelectMany(p => p.Dishes).Select(d => d.RecipeId)));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
