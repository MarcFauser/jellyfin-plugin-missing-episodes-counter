using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// The unwatched missing episodes of some series, by season.
/// </summary>
/// <param name="bySeason">The counts. Seasons without any are left out.</param>
internal sealed class MissingEpisodeCounts(IReadOnlyDictionary<(string SeriesKey, int Season), int> bySeason)
{
    /// <summary>
    /// Gets the result when nothing is missing.
    /// </summary>
    public static MissingEpisodeCounts None { get; } = new(new Dictionary<(string SeriesKey, int Season), int>());

    /// <summary>
    /// Gets the count for one tile.
    /// </summary>
    /// <param name="tile">The season or series.</param>
    /// <returns>How many of its missing episodes are unwatched.</returns>
    public int For(EpisodeTile tile)
    {
        return tile.SeasonNumber is { } season
            ? bySeason.GetValueOrDefault((tile.SeriesKey, season))
            : bySeason.Where(entry => entry.Key.SeriesKey == tile.SeriesKey).Sum(entry => entry.Value);
    }
}
