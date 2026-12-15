using System.Xml.Linq;
using Xunit;

namespace Rawr.Architecture.Tests;

public sealed class ProjectBoundaryTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    [Fact]
    public void Core_has_no_package_references()
    {
        XDocument project = LoadProject("src/Rawr.Core/Rawr.Core.csproj");

        Assert.Empty(project.Descendants("PackageReference"));
    }

    [Fact]
    public void Only_mod_builder_may_reference_SoulsFormats()
    {
        IReadOnlyList<string> projectFiles = RequiredProjectPaths()
            .Select(GetAbsolutePath)
            .ToArray();

        Assert.All(projectFiles, path => Assert.True(File.Exists(path), $"Required project does not exist: {path}"));

        IEnumerable<string> consumers = projectFiles
            .Where(path => LoadProjectFile(path)
                .Descendants("ProjectReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Any(include => include is not null
                    && Path.GetFileNameWithoutExtension(include).Equals(
                        "SoulsFormats",
                        StringComparison.OrdinalIgnoreCase)))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>();

        Assert.Equal(["Rawr.ModBuilder"], consumers.ToArray());
    }

    [Fact]
    public void UI_has_no_WPF_dependency()
    {
        XDocument project = LoadProject("src/Rawr.UI/Rawr.UI.csproj");
        IEnumerable<string> packageNames = project
            .Descendants("PackageReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>();
        IEnumerable<string> frameworkNames = project
            .Descendants("FrameworkReference")
            .Select(reference => (string?)reference.Attribute("Include"))
            .OfType<string>();

        Assert.Equal("Microsoft.NET.Sdk.Razor", (string?)project.Root?.Attribute("Sdk"));
        Assert.Contains(project.Descendants("TargetFramework"), element => element.Value == "net10.0");
        Assert.DoesNotContain(packageNames, name => name.Contains("Wpf", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            frameworkNames,
            name => name.StartsWith("Microsoft.WindowsDesktop", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            project.Descendants("UseWPF"),
            element => bool.TryParse(element.Value, out bool enabled) && enabled);
    }

    [Fact]
    public void Desktop_hosts_UI_through_the_WPF_Blazor_WebView()
    {
        XDocument project = LoadProject("src/Rawr.Desktop/Rawr.Desktop.csproj");

        Assert.Equal("Microsoft.NET.Sdk.Razor", (string?)project.Root?.Attribute("Sdk"));
        Assert.Contains(project.Descendants("ProjectReference"), reference =>
        {
            string? include = (string?)reference.Attribute("Include");
            return include is not null
                && Path.GetFileNameWithoutExtension(include).Equals(
                    "Rawr.UI",
                    StringComparison.OrdinalIgnoreCase);
        });
        Assert.Contains(
            project.Descendants("PackageReference"),
            reference => ((string?)reference.Attribute("Include"))
                ?.Equals("Microsoft.AspNetCore.Components.WebView.Wpf", StringComparison.OrdinalIgnoreCase) == true);
        Assert.Contains(
            project.Descendants("UseWPF"),
            element => bool.TryParse(element.Value, out bool enabled) && enabled);
    }

    private static XDocument LoadProject(string relativePath)
    {
        string path = GetAbsolutePath(relativePath);
        Assert.True(File.Exists(path), $"Required project does not exist: {path}");
        return LoadProjectFile(path);
    }

    private static XDocument LoadProjectFile(string path) => XDocument.Load(path);

    private static string GetAbsolutePath(string relativePath) =>
        Path.Combine(RepositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));

    private static IEnumerable<string> RequiredProjectPaths()
    {
        yield return "src/Rawr.Core/Rawr.Core.csproj";
        yield return "src/Rawr.Infrastructure/Rawr.Infrastructure.csproj";
        yield return "src/Rawr.ModBuilder/Rawr.ModBuilder.csproj";
        yield return "src/Rawr.UI/Rawr.UI.csproj";
        yield return "src/Rawr.Desktop/Rawr.Desktop.csproj";
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, ".gitignore")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the RAWR repository root.");
    }
}
