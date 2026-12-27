using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Recipes;

namespace WhatsForDinner.Application.Ports;

public interface IBookletPrinter
{
    /// <summary>A cover with the weeks, then the PDF of every dish.</summary>
    byte[] Print(Booklet booklet);

    /// <summary>The PDF of one recipe.</summary>
    byte[] PrintRecipe(RecipeSheet sheet);
}
