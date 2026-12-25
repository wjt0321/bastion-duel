using BastionDuel.Core.Data;

namespace BastionDuel.Core.Tests;

internal static class TestData
{
    public static string DirectoryPath { get; } = LocateDataDirectory();

    public static GameData Load() => GameDataLoader.LoadFromDirectory(DirectoryPath);

    private static string LocateDataDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "data");
            if (File.Exists(Path.Combine(candidate, "units.json")) &&
                File.Exists(Path.Combine(candidate, "m1", "human_mirror.json")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            $"Could not locate BastionDuel/data from {AppContext.BaseDirectory}.");
    }
}

/// <summary>
/// Copies the repository data directory into a temp folder so tests can load
/// custom presets or canonical parameters through GameDataLoader.LoadFromDirectory.
/// Never edits generated data in place or mutates AbilityRules via WithSlice.
/// </summary>
internal sealed class TempDataCopy : IDisposable
{
    public TempDataCopy()
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "bastionduel-data-copy-" + Guid.NewGuid().ToString("N"));
        CopyDirectory(TestData.DirectoryPath, Path);
    }

    public string Path { get; }

    public void EditSlice(Action<System.Text.Json.Nodes.JsonObject> edit) =>
        EditDocument(System.IO.Path.Combine("m1", "human_mirror.json"), edit);

    public void EditAbilities(Action<System.Text.Json.Nodes.JsonObject> edit) =>
        EditDocument("abilities.json", edit);

    public void EditUnits(Action<System.Text.Json.Nodes.JsonObject> edit) =>
        EditDocument("units.json", edit);

    public void EditProduction(string fileName, Action<System.Text.Json.Nodes.JsonObject> edit) =>
        EditDocument(fileName, edit);

    public void ClearPresetMoveSpeedOverrides()
    {
        foreach (var file in System.IO.Directory.GetFiles(Path, "*_production.json"))
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(file))!.AsObject();
            if (node["unit_overrides"] is System.Text.Json.Nodes.JsonObject overrides)
            {
                foreach (var pair in overrides.ToList())
                {
                    pair.Value?.AsObject().Remove("move_speed");
                }
            }

            System.IO.File.WriteAllText(file, node.ToJsonString());
        }
    }

    private void EditDocument(string relativePath, Action<System.Text.Json.Nodes.JsonObject> edit)
    {
        var fullPath = System.IO.Path.Combine(Path, relativePath);
        var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(fullPath))!.AsObject();
        edit(node);
        File.WriteAllText(fullPath, node.ToJsonString());
    }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, System.IO.Path.Combine(destination, System.IO.Path.GetFileName(file)));
        }

        foreach (var directory in Directory.GetDirectories(source))
        {
            CopyDirectory(
                directory,
                System.IO.Path.Combine(destination, System.IO.Path.GetFileName(directory)));
        }
    }
}
