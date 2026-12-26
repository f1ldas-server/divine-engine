using System.Text.Json;
using System.Text.Json.Serialization;
using IOPath = System.IO.Path;

namespace Divine.Engine;

/// <summary>Describes how a configuration value was obtained.</summary>
public enum ConfigurationLoadStatus { Loaded, CreatedDefaults, InvalidDefaults }

/// <summary>Value and diagnostics returned by a configuration load.</summary>
public sealed record ConfigurationLoadResult<T>(T Value, ConfigurationLoadStatus Status, string? Diagnostic = null)
    where T : class;

/// <summary>Loads and atomically saves JSON settings while preserving invalid user files.</summary>
public sealed class ConfigurationStore<T> where T : class
{
    public string Path { get; }
    private readonly Func<T> _createDefaults;
    private readonly Func<T, string?>? _validate;
    private readonly JsonSerializerOptions _options;

    public ConfigurationStore(string path, Func<T> createDefaults,
        Func<T, string?>? validate = null, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(createDefaults);
        Path = IOPath.GetFullPath(path);
        _createDefaults = createDefaults;
        _validate = validate;
        _options = options is null
            ? new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = true,
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
                AllowDuplicateProperties = false
            }
            : new JsonSerializerOptions(options);
    }

    /// <summary>Returns defaults for a missing or invalid file. Invalid files are never changed by Load.</summary>
    public ConfigurationLoadResult<T> Load()
    {
        FileStream stream;
        try
        {
            stream = File.OpenRead(Path);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(_createDefaults(), ConfigurationLoadStatus.CreatedDefaults);
        }

        T? value;
        try
        {
            using (stream)
                value = JsonSerializer.Deserialize<T>(stream, _options);
        }
        catch (JsonException error)
        {
            return Invalid(error.Message);
        }

        if (value is null)
            return Invalid("The configuration file contained JSON null instead of an object.");

        string? validationError = _validate?.Invoke(value);
        return string.IsNullOrWhiteSpace(validationError)
            ? new(value, ConfigurationLoadStatus.Loaded)
            : Invalid(validationError);
    }

    /// <summary>Validates and atomically replaces the file using a flushed temporary file in the same directory.</summary>
    public void Save(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        string? validationError = _validate?.Invoke(value);
        if (!string.IsNullOrWhiteSpace(validationError))
            throw new ArgumentException($"Configuration is invalid: {validationError}", nameof(value));

        string directory = IOPath.GetDirectoryName(Path)
            ?? throw new InvalidOperationException("The configuration path has no parent directory.");
        Directory.CreateDirectory(directory);
        string temporaryPath = IOPath.Combine(directory,
            $".{IOPath.GetFileName(Path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.WriteThrough))
            {
                JsonSerializer.Serialize(stream, value, _options);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, Path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private ConfigurationLoadResult<T> Invalid(string diagnostic) =>
        new(_createDefaults(), ConfigurationLoadStatus.InvalidDefaults, diagnostic);
}
