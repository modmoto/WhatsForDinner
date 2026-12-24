using WhatsForDinner.Domain.Recipes;
using WhatsForDinner.Domain.Shopping;

namespace WhatsForDinner.Application.Ports;

/// <summary>To be posted by the user's browser, because only there the shop knows the user and the basket.</summary>
public sealed record BasketForm(Uri Action, string Field, string Value);

/// <summary>A shop that proposes products for a list.</summary>
public interface IBasketHandover
{
    BasketForm FormFor(IsoWeek week, IReadOnlyList<ShoppingItem> items);
}
