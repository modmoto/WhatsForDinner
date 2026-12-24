using WhatsForDinner.Application.Planning;

namespace WhatsForDinner.Application.Ports;

/// <summary>One PDF to print: a cover, then every recipe.</summary>
public interface IBookletPrinter
{
    byte[] Print(Booklet booklet);
}
