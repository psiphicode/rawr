using System.IO;
using System.Text.Json;
using Rawr.Desktop.Bootstrap;
using Xunit;

namespace Rawr.Desktop.Tests;

public sealed class StaticWebAssetTests
{
    private const string SidebarImage = "_content/Rawr.UI/images/ranni_white_outline.png";

    [Fact]
    public void Packaged_content_is_loaded_from_Resources_with_development_fallback()
    {
        const string relative = "wwwroot/index.html";
        string root = Path.Combine(Path.GetTempPath(), "rawr-content-" + System.Guid.NewGuid());
        try
        {
            string development = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(development)!);
            File.WriteAllText(development, "development");
            Assert.Equal(development, DesktopContent.ResolveContentPath(root, relative));
            string packaged = Path.Combine(root, "Resources", relative);
            Directory.CreateDirectory(Path.GetDirectoryName(packaged)!);
            File.WriteAllText(packaged, "packaged");
            Assert.Equal(packaged, DesktopContent.ResolveContentPath(root, relative));
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void Desktop_publishes_only_the_Ranni_asset_used_by_the_sidebar()
    {
        string manifestPath = Path.Combine(
            AppContext.BaseDirectory,
            $"{typeof(App).Assembly.GetName().Name}.staticwebassets.endpoints.json");
        Assert.True(File.Exists(manifestPath), $"Static web asset manifest was not found at {manifestPath}.");

        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
        string[] routes = manifest.RootElement
            .GetProperty("Endpoints")
            .EnumerateArray()
            .Select(endpoint => endpoint.GetProperty("Route").GetString())
            .OfType<string>()
            .ToArray();

        Assert.DoesNotContain("_content/Rawr.UI/images/ranni.png", routes);
        Assert.Contains(SidebarImage, routes);
    }

    [Fact]
    public void Development_manifest_resolves_the_sidebar_image_to_an_existing_file()
    {
        string manifestPath = Path.Combine(
            AppContext.BaseDirectory,
            $"{typeof(App).Assembly.GetName().Name}.staticwebassets.runtime.json");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(manifestPath));
        JsonElement node = manifest.RootElement.GetProperty("Root");
        foreach (string segment in SidebarImage.Split('/'))
            node = node.GetProperty("Children").GetProperty(segment);

        JsonElement asset = node.GetProperty("Asset");
        int index = asset.GetProperty("ContentRootIndex").GetInt32();
        string root = manifest.RootElement.GetProperty("ContentRoots")[index].GetString()!;
        string path = Path.Combine(root, asset.GetProperty("SubPath").GetString()!);
        Assert.True(File.Exists(path), $"Sidebar artwork was not found at {path}.");
    }
}
