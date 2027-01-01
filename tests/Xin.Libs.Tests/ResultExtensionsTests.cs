using System;
using System.Threading.Tasks;
using Xin.Libs.Results;
using Xunit;

namespace Xin.Libs.Tests;

public class ResultExtensionsTests
{
    [Fact]
    public async Task ToResultWrapsTheCompletedTaskValue()
    {
        var result = await Task.FromResult(42).ToResult();
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public async Task ToResultThrowsWhenTheTaskIsNull()
    {
        Task<int> task = null!;
        await Assert.ThrowsAsync<ArgumentNullException>(() => task.ToResult());
    }

    [Fact]
    public void ToValueOrThrowReturnsTheSuccessValue()
    {
        Assert.Equal(42, Result<int>.Success(42).ToValueOrThrow());
    }

    [Fact]
    public void ToValueOrThrowThrowsInvalidOperationWithoutAFactory()
    {
        var failed = Result<int>.Failure(new ValidationError("Invalid"));
        Assert.Throws<InvalidOperationException>(() => failed.ToValueOrThrow());
    }

    [Fact]
    public void ToValueOrThrowPassesTheOriginalErrorToTheFactory()
    {
        var error = new ValidationError("Invalid");
        var failed = Result<int>.Failure(error);
        Error? passed = null;
        var expected = new InvalidOperationException("factory");

        var thrown = Assert.Throws<InvalidOperationException>(() =>
            failed.ToValueOrThrow(value =>
            {
                passed = value;
                return expected;
            })
        );

        Assert.Same(error, passed);
        Assert.Same(expected, thrown);
    }

    [Fact]
    public void ToValueOrThrowPassesUnknownErrorForADefaultResult()
    {
        Error? passed = null;

        Assert.Throws<InvalidOperationException>(() =>
            default(Result<int>).ToValueOrThrow(value =>
            {
                passed = value;
                return new InvalidOperationException("factory");
            })
        );

        Assert.Same(UnknownError.Instance, passed);
    }
}
