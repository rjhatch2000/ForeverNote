using System.Reflection;

namespace ForeverNote.Tests.Infrastructure;

public static class Paths
{
    public static string Repository { get; } = Get("RepositoryRoot");
    public static string App { get; } = Path.Combine(Repository, "Presentation", "ForeverNote.MVC");
    public static string AppProgram { get; } = Path.Combine(App, Get("AppOutput"), "ForeverNote.MVC.dll");

    private static string Get(string name) =>
        typeof(Paths).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(x => x.Key == name).Value!;
}
