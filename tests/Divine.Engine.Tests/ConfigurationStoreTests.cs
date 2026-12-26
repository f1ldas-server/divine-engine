using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class ConfigurationStoreTests
{
    [TestMethod]
    public void MissingFileReturnsDefaultsWithoutCreatingFile()
    {
        using var folder = new TemporaryFolder();
        var store = CreateStore(folder.File("settings.json"));
        var result = store.Load();
        Assert.AreEqual(ConfigurationLoadStatus.CreatedDefaults, result.Status);
        Assert.AreEqual(1280, result.Value.Width);
        Assert.IsFalse(File.Exists(store.Path));
    }

    [TestMethod]
    public void ValidFileRoundTripsWithCamelCaseNames()
    {
        using var folder = new TemporaryFolder();
        var store = CreateStore(folder.File("settings.json"));
        store.Save(new Settings { Width = 1600, Height = 900 });
        var result = store.Load();
        Assert.AreEqual(ConfigurationLoadStatus.Loaded, result.Status);
        Assert.AreEqual(1600, result.Value.Width);
        StringAssert.Contains(File.ReadAllText(store.Path), "\"width\": 1600");
    }

    [TestMethod]
    public void MalformedJsonReturnsDefaultsAndPreservesOriginal()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("settings.json");
        const string invalid = "{ definitely not json";
        File.WriteAllText(path, invalid);
        var result = CreateStore(path).Load();
        Assert.AreEqual(ConfigurationLoadStatus.InvalidDefaults, result.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Diagnostic));
        Assert.AreEqual(invalid, File.ReadAllText(path));
    }

    [TestMethod]
    public void JsonNullReturnsDefaultsAndPreservesOriginal()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("settings.json");
        File.WriteAllText(path, "null");
        var result = CreateStore(path).Load();
        Assert.AreEqual(ConfigurationLoadStatus.InvalidDefaults, result.Status);
        Assert.AreEqual("null", File.ReadAllText(path));
    }

    [TestMethod]
    public void ValidationFailureReturnsDefaultsAndPreservesOriginal()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("settings.json");
        const string original = """{"width":-1,"height":720}""";
        File.WriteAllText(path, original);
        var result = CreateStore(path).Load();
        Assert.AreEqual(ConfigurationLoadStatus.InvalidDefaults, result.Status);
        StringAssert.Contains(result.Diagnostic!, "Width");
        Assert.AreEqual(1280, result.Value.Width);
        Assert.AreEqual(original, File.ReadAllText(path));
    }

    [TestMethod]
    public void SaveRejectsInvalidValuesWithoutReplacingExistingFile()
    {
        using var folder = new TemporaryFolder();
        string path = folder.File("settings.json");
        var store = CreateStore(path);
        store.Save(new Settings());
        string original = File.ReadAllText(path);
        Assert.ThrowsExactly<ArgumentException>(() => store.Save(new Settings { Width = 0 }));
        Assert.AreEqual(original, File.ReadAllText(path));
    }

    [TestMethod]
    public void SaveCreatesDirectoriesAndReplacesFile()
    {
        using var folder = new TemporaryFolder();
        var store = CreateStore(folder.File("nested", "settings.json"));
        store.Save(new Settings { Width = 1920, Height = 1080 });
        store.Save(new Settings { Width = 1366, Height = 768 });
        var result = store.Load();
        Assert.AreEqual(ConfigurationLoadStatus.Loaded, result.Status);
        Assert.AreEqual(1366, result.Value.Width);
        Assert.AreEqual(768, result.Value.Height);
        Assert.HasCount(1, Directory.GetFiles(Path.GetDirectoryName(store.Path)!));
    }

    [TestMethod]
    [DataRow("{\"widht\":720}")]
    [DataRow("{\"width\":720,\"width\":800}")]
    public void AmbiguousOrUnknownSettingsAreRejected(string json)
    {
        using var folder = new TemporaryFolder();
        var store = CreateStore(folder.File("settings.json"));
        File.WriteAllText(store.Path, json);
        Assert.AreEqual(ConfigurationLoadStatus.InvalidDefaults, store.Load().Status);
        Assert.AreEqual(json, File.ReadAllText(store.Path));
    }

    [TestMethod]
    public void FailedSerializationLeavesOnlyTheOriginalFile()
    {
        using var folder = new TemporaryFolder();
        var store = new ConfigurationStore<object>(folder.File("settings.json"), () => new object());
        store.Save(new Settings());
        string original = File.ReadAllText(store.Path);
        var cycle = new List<object>();
        cycle.Add(cycle);
        Assert.ThrowsExactly<System.Text.Json.JsonException>(() => store.Save(cycle));
        Assert.AreEqual(original, File.ReadAllText(store.Path));
        Assert.HasCount(1, Directory.GetFiles(Path.GetDirectoryName(store.Path)!));
    }

    private static ConfigurationStore<Settings> CreateStore(string path) =>
        new(path, () => new Settings(), value => value.Width <= 0 ? "Width must be positive." : null);

    private sealed class Settings
    {
        public int Width { get; set; } = 1280;
        public int Height { get; set; } = 720;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory();
        public string File(params string[] parts) => Path.Combine(_folder.FullName, Path.Combine(parts));
        public void Dispose() => _folder.Delete(recursive: true);
    }
}
