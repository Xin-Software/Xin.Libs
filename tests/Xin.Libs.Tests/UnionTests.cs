#if NET11_0_OR_GREATER
using Xin.Libs.Results;
using Xunit;

namespace Xin.Libs.Tests;

public class UnionTests
{
    [Fact]
    public void SwitchHandlesBothResultCases()
    {
        static string Describe(Result<int> result) => result.AsUnion() switch
        {
            Success<int>(var value) => $"Found {value} items",
            Error error => error.Message
        };

        Assert.Equal("Found 42 items", Describe(Result<int>.Success(42)));
        Assert.Equal("Invalid", Describe(Result<int>.Failure(new ValidationError("Invalid"))));
    }

    [Fact]
    public void SuccessfulNullHasAnExplicitCase()
    {
        Assert.True(Result<string?>.Success(null).AsUnion() is Success<string?>(null));
    }

    [Fact]
    public void ErrorPayloadIsDistinctFromFailure()
    {
        var error = new ConcurrencyError("Conflict");
        Assert.True(Result<Error>.Success(error).AsUnion() is Success<Error>(var value) && value == error);
        Assert.True(Result<Error>.Failure(error).AsUnion() is ConcurrencyError failure && failure == error);
    }

    [Fact]
    public void DefaultResultUsesTheSameFallbackAsMatch()
    {
        Assert.True(default(Result<int>).AsUnion() is UnknownError);
    }

    [Fact]
    public void DecisionsPreserveTheDenialReason()
    {
        Assert.True(Decision.Allow().AsUnion() is Allowed);
        Assert.True(Decision.Deny("Closed").AsUnion() is Denied("Closed"));
        Assert.True(default(Decision).AsUnion() is Denied(null));
    }
}
#endif
