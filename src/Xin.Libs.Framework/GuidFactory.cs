namespace Xin.Libs.Framework;

public static class GuidFactory
{
    public static Guid New() => Guid.CreateVersion7();
}
