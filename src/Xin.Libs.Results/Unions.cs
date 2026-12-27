#if NET11_0_OR_GREATER
namespace Xin.Libs.Results;

// The wrapper distinguishes a successful null or Error payload from a failure.
public readonly record struct Success<T>(T Value);
public union ResultUnion<T>(Success<T>, Error);

public readonly record struct Allowed;
public readonly record struct Denied(string? Reason);
public union DecisionUnion(Allowed, Denied);

public static class UnionExtensions
{
    public static ResultUnion<T> AsUnion<T>(this Result<T> result) =>
        result.IsSuccess ? new Success<T>(result.Value!) : result.Error.OrUnknown();

    public static DecisionUnion AsUnion(this Decision decision) =>
        decision.IsAllowed ? new Allowed() : new Denied(decision.Reason);
}
#endif
