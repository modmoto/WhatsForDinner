using WhatsForDinner.Contracts;

namespace WhatsForDinner.Adapters.Rest;

/// <summary>Who runs the app, for imprint and privacy page. Not in the repo because it is public.</summary>
public sealed class OperatorOptions
{
    public string Name { get; set; } = "";
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";

    public OperatorDto? ToDto() =>
        new[] { Name, Street, City, Email }.Any(string.IsNullOrWhiteSpace) ? null : new(Name, Street, City, Phone, Email);
}
