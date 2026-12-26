using System.Text.Json;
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
        File.WriteAllText(path, "{\"width\":-1,\"height\":720}");
        var result = CreateStore(path).Load();
        Assert.AreEqual(ConfigurationLoadStatus.InvalidDefaults, result.Status);
        StringAssert.Contains(result.Diagnostic!, "Width");
        Assert.AreEqual(-1, JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))!.Width);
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
        Assert.AreEqual(1, Directory.GetFiles(System.IO.Path.GetDirectoryName(store.Path)!).Length);
    }

    private static ConfigurationStore<Settings> CreateStore(string path) => new(path, () => new Settings(), Validate);

    private static string? Validate(Settings value)
    {
        if (value.Width is < 320 or > 16384) return "Width must be between 320 and 16384 pixels.";
        if (value.Height is < 240 or > 16384) return "Height must be between 240 and 16384 pixels.";
        if (value.FrameRateLimit is not null and (< 0 or > 1000)) return "Frame rate limit must be null or between 0 and 1000.";
        return null;
    }

    private sealed class Settings
    {
        public int Width { get; set; } = 1280;
        public int Height { get; set; } = 720;
        public int? FrameRateLimit { get; set; }
    }

    private sealed class TemporaryFolder : IDisposable
    {
        private readonly string _path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        public TemporaryFolder() => Directory.CreateDirectory(_path);
        public string File(params string[] parts) => parts.Aggregate(_path, (current, part) => System.IO.Path.Combine(current, part));
        public void Dispose() => Directory.Delete(_path, recursive: true);
    }
}
