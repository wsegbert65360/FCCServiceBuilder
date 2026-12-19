namespace ServiceBuilder.Tests;

internal static class Fixture
{
    /// <summary>Full path of a file in the Fixtures folder (copied next to the test assembly).</summary>
    public static string Path(string name) =>
        System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
}
