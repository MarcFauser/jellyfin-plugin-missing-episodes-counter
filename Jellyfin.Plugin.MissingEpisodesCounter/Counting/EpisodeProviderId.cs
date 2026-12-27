using System;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Counting;

/// <summary>
/// The id an online database has for an episode.
/// </summary>
/// <param name="EpisodeId">The id of the entry in Jellyfin.</param>
/// <param name="Provider">The database, for example <c>Tvdb</c>.</param>
/// <param name="Value">The id there.</param>
internal readonly record struct EpisodeProviderId(Guid EpisodeId, string Provider, string Value);
