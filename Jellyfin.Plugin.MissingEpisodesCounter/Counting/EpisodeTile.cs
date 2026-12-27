using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// Which episodes a season or series stands for.
/// </summary>
/// <remarks>
/// By the series' presentation key and the season number, not by parent id: a series spread over
/// several release folders is one tile, and its seasons and episodes hang under different folders.
/// </remarks>
/// <param name="SeriesKey">The presentation key all folders of the series share.</param>
/// <param name="SeasonNumber">The season number, or <c>null</c> for the whole series.</param>
internal readonly record struct EpisodeTile(string SeriesKey, int? SeasonNumber)
{
    /// <summary>
    /// Tells whether an item can be such a tile at all.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns><c>true</c> for a season or a series.</returns>
    public static bool IsTile(BaseItem item) => item is Season or Series;

    /// <summary>
    /// Describes an item as a tile.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The tile, or <c>null</c> when the item is neither season nor series, or lacks what identifies it.</returns>
    public static EpisodeTile? Of(BaseItem item)
    {
        return item switch
        {
            Series series when series.GetPresentationUniqueKey() is { Length: > 0 } key => new EpisodeTile(key, null),
            Season { IndexNumber: { } number, SeriesPresentationUniqueKey: { Length: > 0 } key } => new EpisodeTile(key, number),
            _ => null
        };
    }
}
