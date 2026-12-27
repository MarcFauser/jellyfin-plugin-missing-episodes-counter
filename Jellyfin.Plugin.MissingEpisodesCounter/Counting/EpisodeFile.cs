using System;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// One of the files of a series that has some episode more than once.
/// </summary>
/// <param name="Episode">What the file contains.</param>
/// <param name="PrimaryVersion">The entry this file is only an alternate version of, or <c>null</c>.</param>
/// <param name="Counted">Whether Jellyfin counts the file for this user. It leaves out alternate versions and what the user may not see.</param>
/// <param name="Watched">Whether the user has watched this file.</param>
internal readonly record struct EpisodeFile(AvailableEpisode Episode, Guid? PrimaryVersion, bool Counted, bool Watched);
