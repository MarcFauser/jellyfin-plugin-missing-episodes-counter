using System;
using Xunit;

namespace Jellyfin.Plugin.MissingEpisodesCounter.Tests;

/// <summary>
/// Series that have an episode more than once: how many of the files Jellyfin counts are too many.
/// </summary>
public sealed class ExtraFileTests : IDisposable
{
    private readonly TestLibrary _library = new();

    public void Dispose() => _library.Dispose();

    /// <summary>Season 1 in 4K and in 1080p, season 2 only in 1080p.</summary>
    [Fact]
    public void AnEpisodeInTwoVersionsCountsOnce()
    {
        for (var number = 1; number <= 3; number++)
        {
            _library.AddFile("show", 1, number);
            _library.AddFile("show", 1, number);
            _library.AddFile("show", 2, number);
        }

        Assert.Equal(3, _library.CountExtraFiles("show", 1));
        Assert.Equal(0, _library.CountExtraFiles("show", 2));
        Assert.Equal(3, _library.CountExtraFiles("show"));
    }

    [Fact]
    public void ThreeVersionsAreTwoTooMany()
    {
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1);

        Assert.Equal(2, _library.CountExtraFiles("show", 1));
    }

    /// <summary>Jellyfin still counts the other file as unwatched, so that one is too many.</summary>
    [Fact]
    public void WatchedInOneVersionIsWatched()
    {
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 1, 1);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void WhatSomebodyElseHasWatchedChangesNothing()
    {
        _library.AddFile("show", 1, 1, watchedBy: _library.OtherUser);
        _library.AddFile("show", 1, 1, watchedBy: _library.OtherUser);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void TheSameNumberInAnotherSeasonIsAnotherEpisode()
    {
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 2, 1);
        _library.AddFile("show", 2, 1);

        Assert.Equal(1, _library.CountExtraFiles("show", 2));
    }

    [Fact]
    public void WatchedInBothVersionsLeavesNothingToTakeOff()
    {
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 1, 2);

        Assert.Equal(0, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void EveryEpisodeOnceLeavesNothingToTakeOff()
    {
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 2);
        _library.AddFile("show", 2, 1);
        _library.AddFile("other show", 1, 1);
        _library.AddMissing("show", 1, 1);

        Assert.Equal(0, _library.CountExtraFiles("show"));
        Assert.Equal(0, _library.CountExtraFiles("other show"));
    }

    /// <summary>One version has episodes 1 and 2 in one file, the other in two. That is two episodes.</summary>
    [Fact]
    public void ADoubleEpisodeNextToSingleOnes()
    {
        _library.AddFile("show", 1, 1, lastNumber: 2);
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 2);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void ADoubleEpisodeOfWhichOneHalfIsWatched()
    {
        _library.AddFile("show", 1, 1, lastNumber: 2);
        _library.AddFile("show", 1, 1, watchedBy: _library.User);
        _library.AddFile("show", 1, 2);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void AWatchedDoubleEpisodeCoversBothSingleOnes()
    {
        _library.AddFile("show", 1, 1, lastNumber: 2, watchedBy: _library.User);
        _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 2);

        Assert.Equal(2, _library.CountExtraFiles("show", 1));
    }

    /// <summary>Jellyfin counts a double episode once, and so it stays.</summary>
    [Fact]
    public void ADoubleEpisodeInTwoVersionsCountsOnce()
    {
        _library.AddFile("show", 1, 1, lastNumber: 2);
        _library.AddFile("show", 1, 1, lastNumber: 2);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
    }

    /// <summary>Jellyfin leaves out the versions it has put together itself, so they are not too many.</summary>
    [Fact]
    public void AnAlternateVersionIsNotCountedByJellyfin()
    {
        var first = _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1, primaryVersion: first);
        var second = _library.AddFile("show", 1, 2);
        _library.AddFile("show", 1, 2, primaryVersion: second, watchedBy: _library.User);

        Assert.Equal(0, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void AnAlternateVersionThatIsWatchedCoversTheOtherFolder()
    {
        var first = _library.AddFile("show", 1, 1);
        _library.AddFile("show", 1, 1, primaryVersion: first, watchedBy: _library.User);
        _library.AddFile("show", 1, 1);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void AFileTheUserMayNotSeeIsNotTooMany()
    {
        _library.AddFile("show", 1, 1);
        _library.Hidden = _library.AddFile("show", 1, 1);

        Assert.Equal(0, _library.CountExtraFiles("show", 1));
    }

    [Fact]
    public void ALastNumberBelowTheFirstIsIgnored()
    {
        _library.AddFile("show", 1, 5, lastNumber: 2);
        _library.AddFile("show", 1, 5, lastNumber: 2);
        _library.AddMissing("show", 1, 5);

        Assert.Equal(1, _library.CountExtraFiles("show", 1));
        Assert.Equal(0, _library.Count("show", 1));
    }

    [Fact]
    public void NothingAskedForNeedsNoDatabase()
    {
        Assert.Equal(0, _library.Counter.CountUnwatchedExtraFiles([], _library.User).For(new Counting.EpisodeTile("show", null)));
        Assert.Equal(0, _library.Opened);
    }
}
