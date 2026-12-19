using FluentAssertions;
using Xiletrade.Library.Models.Application.LiveSearch;

namespace Xiletrade.Test.CI.Live;

public sealed class LiveFetchQueueTests
{
    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

    private readonly LiveFetchQueue<string> _queue = new(At(8));

    [Fact]
    public void Keeps_The_Newest_Result_Of_A_Live()
    {
        _queue.Add("a", "old", At(0));
        _queue.Add("a", "new", At(1));

        _queue.TryTake(At(2), out _, out var token).Should().BeTrue();
        token.Should().Be("new");
        _queue.TryTake(At(2), out _, out _).Should().BeFalse();
    }

    [Fact]
    public void A_Noisy_Live_Does_Not_Go_Before_One_Never_Served()
    {
        _queue.Add("noisy", "n1", At(0));
        _queue.TryTake(At(0), out _, out _);
        _queue.Add("noisy", "n2", At(1));
        _queue.Add("rare", "r1", At(2));

        _queue.TryTake(At(3), out var first, out _);
        _queue.TryTake(At(6), out var second, out _);

        first.Should().Be("rare");
        second.Should().Be("noisy");
    }

    [Fact]
    public void Lives_Take_Turns()
    {
        _queue.Add("a", "a1", At(0));
        _queue.TryTake(At(0), out _, out _);
        _queue.Add("b", "b1", At(1));
        _queue.TryTake(At(1), out _, out _);
        _queue.Add("b", "b2", At(2));
        _queue.Add("a", "a2", At(3));

        _queue.TryTake(At(4), out var next, out _);

        next.Should().Be("a");
    }

    [Fact]
    public void Expired_Results_Are_Not_Fetched()
    {
        _queue.Add("a", "old", At(0));
        _queue.Add("b", "fresh", At(5));

        _queue.TryTake(At(9), out var key, out _).Should().BeTrue();
        key.Should().Be("b");
        _queue.Count.Should().Be(0);
    }

    [Fact]
    public void Forgotten_Live_Is_Not_Fetched()
    {
        _queue.Add("a", "a1", At(0));
        _queue.Forget("a");

        _queue.TryTake(At(1), out _, out _).Should().BeFalse();
    }
}
