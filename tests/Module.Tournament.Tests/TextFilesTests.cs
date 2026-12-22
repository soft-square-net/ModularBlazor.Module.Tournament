using System.Reflection;
using System.Text.Json;
using soft.square.net.Module.Tournament.Pages;

namespace soft.square.net.Module.Tournament.Tests;

/// <summary>
/// The platform reads each module's texts into a dictionary when the client module is
/// uploaded; a key that appears twice in a file fails that upload with a 500.
/// </summary>
public class TextFilesTests
{
    [Theory]
    [InlineData("ar")]
    [InlineData("en")]
    public void NoKeyAppearsTwice(string culture)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Module.Tournament", "i18n", $"{culture}.json")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir!.FullName, "src", "Module.Tournament", "i18n", $"{culture}.json")));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var twice = new List<string>();
        foreach (var p in doc.RootElement.EnumerateObject())
            if (!seen.Add(p.Name)) twice.Add(p.Name);

        Assert.Empty(twice);
    }
}
