namespace WhatsForDinner.Contracts;

/// <summary>Widths in which a picture can be asked for with "w" besides its original.</summary>
public static class PictureWidths
{
    public static readonly IReadOnlyList<int> All = [400, 640, 960];
}
