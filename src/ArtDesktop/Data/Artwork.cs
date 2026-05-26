namespace ArtDesktop.Data;

public class Artwork
{
    public required string ArtistLink { get; init; }
    public required string Attribution { get; init; }
    public required string AttributionLink { get; init; }
    public required string Creator { get; init; }
    public required string Image { get; init; }
    public required string Link { get; init; }
    public required string Title { get; init; }
    public string TitleZh { get; init; } = "";
    public required string Source { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
}
