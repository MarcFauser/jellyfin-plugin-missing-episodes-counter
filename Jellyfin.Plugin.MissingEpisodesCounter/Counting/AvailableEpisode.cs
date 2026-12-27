using System;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// An episode with a file. A double episode covers more than one number.
/// </summary>
/// <param name="Id">The id of the entry.</param>
/// <param name="SeriesKey">The presentation key of its series.</param>
/// <param name="Season">The season number.</param>
/// <param name="Number">The episode number, or the first one the file covers.</param>
/// <param name="LastNumber">The last number the file covers.</param>
internal readonly record struct AvailableEpisode(Guid Id, string SeriesKey, int Season, int Number, int LastNumber);
