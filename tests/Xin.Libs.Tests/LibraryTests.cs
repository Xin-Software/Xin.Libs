using System.Threading.Tasks;
using Xin.Libs.Framework;
using Xin.Libs.Results;
using Xunit;

namespace Xin.Libs.Tests;

public class LibraryTests
{
    [Fact]
    public void GuidFactoryCreatesVersion7Identifiers()
    {
        Assert.Equal(7, GuidFactory.New().Version);
    }

    [Fact]
    public void MatchUsesTheSuccessValue()
    {
        var result = Result<int>.Success(21);
        Assert.Equal(42, result.Match(value => value * 2, _ => -1));
    }

    [Fact]
    public async Task BindPreservesTheOriginalFailure()
    {
        var error = new ConcurrencyError("Version changed");
        var failed = Task.FromResult(Result<int>.Failure(error));
        var result = await failed.BindAsync(value => Task.FromResult(Result<string>.Success(value.ToString())));
        Assert.Same(error, result.Error);
    }

    private sealed record Changed(int Id) : Event;

    [Fact]
    public void DrainReturnsEventsOnceInInsertionOrder()
    {
        var sink = new EventSink();
        var first = new Changed(1);
        var second = new Changed(2);
        sink.Add(first);
        sink.Add(second);
        Assert.Equal<Event>(new Event[] { first, second }, sink.Drain());
        Assert.Empty(sink.Drain());
    }

    [Fact]
    public void ClearDiscardsPendingEvents()
    {
        var sink = new EventSink();
        sink.Add(new Changed(1));
        sink.Clear();
        Assert.Empty(sink.Drain());
    }
}
