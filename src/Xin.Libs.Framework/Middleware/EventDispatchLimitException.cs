namespace Xin.Libs.Framework.Middleware;

/// <summary>Event handlers kept producing events until the dispatch limit was reached.</summary>
public sealed class EventDispatchLimitException : InvalidOperationException
{
    public EventDispatchLimitException()
        : base("Max dispatch iterations reached. Possible infinite loop in event handling.") { }
}
