using System.Text.Json;

namespace Divine.Engine;

/// <summary>Describes how a configuration value was obtained.</summary>
public enum ConfigurationLoadStatus { Loaded, CreatedDefaults, InvalidDefaults }

/// <summary>Value and diagnostics returned by a configuration load.</summary>
public sealed record ConfigurationLoadResult<T>(T Value, ConfigurationLoadStatus Status, string? Diagnostic = null)
    where T : class;

/// <summary>Loads and atomically saves JSON settings while preserving invalid user files.</summary>
public sealed class ConfigurationStore<T> where T : class
{
    private readonly string _path;
    private readonly Func<T> _createDefaults;
    private readonly Func<T, string?>? _validate;
    private readonly JsonSerializerOptions _options;

    public ConfigurationStore(string path, Func<T> createDefaults,
        Func<T, string?>? validate = null, JsonSerializerOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(createDefaults);
        _path = System.IO.Path.GetFullPath(path);
        _createDefaults = createDefaults;
        _validate = validate;
        _options = options is null ? new JsonSerializerOptions(JsonSerializerDefaults.General) : new JsonSerializerOptions(options);
        _options.PropertyNamingPolicy ??= JsonNamingPolicy.CamelCase;
        _options.WriteIndented = true;
    }

    public string Path => _path;

    /// <summary>Returns defaults for a missing or invalid file. Invalid files are never changed by Load.</summary>
    public ConfigurationLoadResult<T> Load()
    {
        if (!File.Exists(_path))
            return new(_createDefaults(), ConfigurationLoadStatus.CreatedDefaults);

        T? value;
        try
        {
            using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            value = JsonSerializer.Deserialize<T>(stream, _options);
        }
        catch (JsonException error) { return Invalid(error.Message); }
        catch (NotSupportedException error) { return Invalid(error.Message); }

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

        string directory = System.IO.Path.GetDirectoryName(_path)
            ?? throw new InvalidOperationException("The configuration path has no parent directory.");
        Directory.CreateDirectory(directory);
        string temporaryPath = System.IO.Path.Combine(directory,
            $".{System.IO.Path.GetFileName(_path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 4096, FileOptions.WriteThrough))
            {
                JsonSerializer.Serialize(stream, value, _options);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, _path, overwrite: true);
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
