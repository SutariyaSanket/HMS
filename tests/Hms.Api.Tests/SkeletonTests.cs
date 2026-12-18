namespace Hms.Api.Tests;

public class SkeletonTests
{
    [Fact]
    public void ApiAssembly_IsReferenced()
    {
        var assembly = typeof(Program).Assembly;

        Assert.Equal("Hms.Api", assembly.GetName().Name);
    }
}
