using System.Xml.Linq;

namespace DailyPlants.Tests.Packaging;

[TestClass]
public class AppResourcesTests
{
    private const string AppScheme = "ms-appx:///";
    private const string ToolkitPackage = "CommunityToolkit.WinUI.Controls.SettingsControls";

    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [TestMethod]
    public void App_MergesOnlyDictionariesThatExist() =>
        MissingDictionaries().Should().BeEmpty("a merged dictionary that does not exist crashes the app at startup");

    private static List<string> MissingDictionaries()
    {
        var projectRoot = Path.Combine(RepoRoot(), "src", "DailyPlants");
        List<string> missing = new();
        Queue<string> pending = new([Path.Combine(projectRoot, "App.xaml")]);

        while (pending.TryDequeue(out var current))
        {
            var sources = XDocument.Load(current)
                .Descendants(Presentation + "ResourceDictionary")
                .Select(dictionary => dictionary.Attribute("Source")?.Value)
                .OfType<string>();

            foreach (var source in sources)
            {
                source.Should().StartWith(AppScheme);
                var path = source[AppScheme.Length..];

                var file = Path.Combine(projectRoot, path.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(file))
                {
                    pending.Enqueue(file);
                }
                else if (!IsShippedInPackage(path))
                {
                    missing.Add(source);
                }
            }
        }

        return missing;
    }

    private static bool IsShippedInPackage(string path) =>
        path == $"{ToolkitPackage}/Themes/Generic.xaml"
        && File.Exists(Path.Combine(AppContext.BaseDirectory, $"{ToolkitPackage}.dll"));

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DailyPlants.slnx")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull("the tests run from inside the repository");
        return directory!.FullName;
    }
}
