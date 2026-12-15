using System.Text.Json;
using Shouldly;

namespace Ignis.Plugin.Snippets.Tests;

public class ManifestTests
{
    [Fact]
    public void ThePluginJson_IsTheDesignsManifest()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FindPluginJson()));
        var root = doc.RootElement;

        root.GetProperty("id").GetString().ShouldBe("ignis.snippets");
        root.GetProperty("name").GetString().ShouldBe("Snippets");
        root.GetProperty("keyword").GetString().ShouldBe("sn");
        root.GetProperty("version").GetString().ShouldBe("1.0.1");
        root.GetProperty("startup").GetString().ShouldBe("eager");
        root.GetProperty("protocolVersion").GetInt32().ShouldBe(1);
        root.GetProperty("author").GetString().ShouldBe("Morten Brudvik");
        root.GetProperty("run").GetProperty("command").GetString().ShouldBe("Ignis.Plugin.Snippets.exe");
        root.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ShouldBe(["clipboard", "paste"]);
        root.TryGetProperty("items", out _).ShouldBeFalse();
    }

    static string FindPluginJson()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "plugin.json");
            if (File.Exists(candidate) && File.Exists(Path.Combine(dir.FullName, "Ignis.Plugin.Snippets.csproj")))
                return candidate;
        }
        throw new FileNotFoundException("plugin.json of the repository");
    }
}
