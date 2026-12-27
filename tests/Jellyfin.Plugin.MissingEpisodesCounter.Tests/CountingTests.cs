using System;
using System.Linq;
using Jellyfin.Plugin.MissingEpisodesCounter.Counting;
using Xunit;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// The counting rules, from the database to the number.
/// </summary>
public sealed class CountingTests : IDisposable
{
    private readonly TestLibrary _library = new();

    public void Dispose() => _library.Dispose();

    [Fact]
    public void EveryMissingEpisodeCountsForItsSeasonAndForTheSeries()
    {
        _library.AddFile("show", 1, 1);
        _library.AddMissing("show", 1, 2);
        _library.AddMissing("show", 2, 1);
        _library.AddMissing("show", 2, 2);

        Assert.Equal(1, _library.Count("show", 1));
        Assert.Equal(2, _library.Count("show", 2));
        Assert.Equal(0, _library.Count("show", 3));
        Assert.Equal(3, _library.Count("show"));
    }

    [Fact]
    public void AMissingEpisodeMarkedAsWatchedDoesNotCount()
    {
        _library.AddMissing("show", 1, 1, watchedBy: _library.User);
        _library.AddMissing("show", 1, 2);

        Assert.Equal(1, _library.Count("show", 1));
    }

    [Fact]
    public void WhatSomebodyElseHasWatchedStillCounts()
    {
        _library.AddMissing("show", 1, 1, watchedBy: _library.OtherUser);

        Assert.Equal(1, _library.Count("show", 1));
    }

    [Fact]
    public void AnotherSeriesDoesNotCount()
    {
        _library.AddMissing("show", 1, 1);
        _library.AddMissing("other show", 1, 2);

        Assert.Equal(1, _library.Count("show"));
    }

    [Fact]
    public void SeveralSeriesAreCountedInOneGo()
    {
        _library.AddMissing("first", 1, 1);
        _library.AddMissing("second", 1, 1);
        _library.AddMissing("second", 1, 2);

        var counts = _library.Counter.CountUnwatchedMissing(["first", "second", "third", "first"], _library.User);

        Assert.Equal(1, _library.Opened);
        Assert.Equal([1, 2, 0], new[] { "first", "second", "third" }.Select(key => counts.For(new EpisodeTile(key, null))));
    }

    /// <summary>A series in two release folders has the same missing episode once in each.</summary>
    [Fact]
    public void AnEpisodeMissingInTwoFoldersCountsOnce()
    {
        _library.AddMissing("show", 1, 5);
        _library.AddMissing("show", 1, 5);

        Assert.Equal(1, _library.Count("show", 1));
    }

    [Fact]
    public void WatchedInOneOfTwoFoldersIsWatched()
    {
        _library.AddMissing("show", 1, 5);
        _library.AddMissing("show", 1, 5, watchedBy: _library.User);

        Assert.Equal(0, _library.Count("show", 1));
    }

    /// <summary>Two folders of one series, one with the first half of the season and one with the second.</summary>
    [Fact]
    public void AnEpisodeThatIsInTheOtherFolderIsNotMissing()
    {
        _library.AddFile("show", 1, 1);
        _library.AddMissing("show", 1, 2);
        _library.AddMissing("show", 1, 1);
        _library.AddFile("show", 1, 2);

        Assert.Equal(0, _library.Count("show", 1));
    }

    [Fact]
    public void TheSameNumberInAnotherSeasonIsNoFile()
    {
        _library.AddFile("show", 1, 1);
        _library.AddMissing("show", 2, 1);

        Assert.Equal(1, _library.Count("show", 2));
    }

    [Fact]
    public void ADoubleEpisodeCoversItsSecondNumber()
    {
        _library.AddFile("show", 1, 1, lastNumber: 2);
        _library.AddMissing("show", 1, 2);
        _library.AddMissing("show", 1, 3);

        Assert.Equal(1, _library.Count("show", 1));
    }

    /// <summary>Jellyfin 12 stacks S01E01 and S01E01E02 as two versions of the first episode.</summary>
    [Fact]
    public void ADoubleEpisodeThatIsOnlyAnAlternateVersionCoversItsSecondNumber()
    {
        var first = _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1, lastNumber: 2, primaryVersion: first);
        _library.AddMissing("show", 1, 2);

        Assert.Equal(0, _library.Count("show", 1));
    }

    /// <summary>Files in DVD order, missing episodes in aired order: S03E22 is on disk as S03E20.</summary>
    [Fact]
    public void AnEpisodeThatIsThereUnderAnotherNumberIsNotMissing()
    {
        _library.AddFile("show", 3, 20, tvdb: "236715");
        _library.AddMissing("show", 3, 22, tvdb: "236715");
        _library.AddMissing("show", 3, 23, tvdb: "236799");

        Assert.Equal(1, _library.Count("show", 3));
    }

    [Fact]
    public void AnEpisodeThatIsThereInAnotherSeasonIsNotMissing()
    {
        _library.AddFile("show", 6, 2, tvdb: "4711");
        _library.AddMissing("show", 7, 2, tvdb: "4711");

        Assert.Equal(0, _library.Count("show", 7));
    }

    /// <summary>Both copies carry the id. They are the same episode, so it can still be trusted.</summary>
    [Fact]
    public void AnEpisodeThatIsThereTwiceUnderAnotherNumberIsNotMissing()
    {
        _library.AddFile("show", 3, 20, tvdb: "236715");
        _library.AddFile("show", 3, 20, tvdb: "236715");
        _library.AddMissing("show", 3, 22, tvdb: "236715");

        Assert.Equal(0, _library.Count("show", 3));
    }

    /// <summary>
    /// Two cuts of a show can be kept as two series, and what one has the other can lack. Asked for
    /// together, as on a library page: only then are the files of both looked at in the same count.
    /// </summary>
    [Fact]
    public void TheSameEpisodeInAnotherSeriesIsStillMissing()
    {
        _library.AddFile("remastered", 1, 41, tvdb: "1001");
        _library.AddMissing("remastered", 1, 52, tvdb: "1002");
        _library.AddMissing("tv cut", 1, 41, tvdb: "1001");

        var counts = _library.Counter.CountUnwatchedMissing(["remastered", "tv cut"], _library.User);

        Assert.Equal(1, counts.For(new EpisodeTile("remastered", 1)));
        Assert.Equal(1, counts.For(new EpisodeTile("tv cut", 1)));
    }

    [Fact]
    public void AnIdThatSeveralEpisodesCarryProvesNothing()
    {
        _library.AddFile("show", 1, 1, tvdb: "1");
        _library.AddFile("show", 1, 2, tvdb: "1");
        _library.AddMissing("show", 1, 3, tvdb: "1");

        Assert.Equal(1, _library.Count("show", 1));
    }

    [Fact]
    public void AnEmptyIdProvesNothing()
    {
        _library.AddFile("show", 1, 1, tvdb: string.Empty);
        _library.AddMissing("show", 1, 3, tvdb: string.Empty);

        Assert.Equal(1, _library.Count("show", 1));
    }

    [Fact]
    public void AnEntryWithoutANumberDoesNotCount()
    {
        _library.AddMissing("show", 1, null);
        _library.AddMissing("show", null, 1);
        _library.AddFile("show", 1, null);
        _library.AddMissing("show", 1, 1);

        Assert.Equal(1, _library.Count("show"));
    }

    [Fact]
    public void WhatTheUserMayNotSeeDoesNotCount()
    {
        _library.AddMissing("show", 1, 1);
        _library.Hidden = _library.AddMissing("show", 1, 2);

        Assert.Equal(1, _library.Count("show", 1));
    }

    [Fact]
    public void NothingAskedForNeedsNoDatabase()
    {
        Assert.Equal(0, _library.Counter.CountUnwatchedMissing([], _library.User).For(new EpisodeTile("show", null)));
        Assert.Equal(0, _library.Opened);
    }

    [Fact]
    public void ATileIsASeasonWithANumberOrASeries()
    {
        Assert.Equal(new EpisodeTile("show", null), EpisodeTile.Of(TestLibrary.Series("show")));
        Assert.Equal(new EpisodeTile("show", 0), EpisodeTile.Of(TestLibrary.Season("show", 0)));
        Assert.Null(EpisodeTile.Of(TestLibrary.Season("show", null)));
        Assert.Null(EpisodeTile.Of(TestLibrary.Season(null!, 1)));
        Assert.Null(EpisodeTile.Of(new MediaBrowser.Controller.Entities.Movies.Movie { PresentationUniqueKey = "movie" }));
    }
}
