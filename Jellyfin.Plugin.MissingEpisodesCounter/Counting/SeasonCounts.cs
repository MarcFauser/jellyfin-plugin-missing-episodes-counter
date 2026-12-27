using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// One number for each season of some series.
/// </summary>
/// <param name="bySeason">The numbers. Seasons with nothing to count are left out.</param>
internal sealed class SeasonCounts(IReadOnlyDictionary<(string SeriesKey, int Season), int> bySeason)
{
    /// <summary>
    /// Gets the result when there is nothing to count.
    /// </summary>
    public static SeasonCounts None { get; } = new(new Dictionary<(string SeriesKey, int Season), int>());

    /// <summary>
    /// Gets the number for one tile.
    /// </summary>
    /// <param name="tile">The season or series.</param>
    /// <returns>The number of the season, or the sum of all seasons for a series.</returns>
    public int For(EpisodeTile tile)
    {
        return tile.SeasonNumber is { } season
            ? bySeason.GetValueOrDefault((tile.SeriesKey, season))
            : bySeason.Where(entry => entry.Key.SeriesKey == tile.SeriesKey).Sum(entry => entry.Value);
    }
}
