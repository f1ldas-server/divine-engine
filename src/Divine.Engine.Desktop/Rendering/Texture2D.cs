using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>Sampling between texels for both minification and magnification.</summary>
public enum TextureFilter
{
    Linear,
    Nearest
}

/// <summary>An RGBA8 texture with clamped edges. UV (0, 0) addresses the first row.</summary>
public sealed class Texture2D : IDisposable
{
    private readonly WindowApplication _window;
    private int _handle;

    public int Width { get; }
    public int Height { get; }

    internal Texture2D(WindowApplication window, int width, int height, byte[] rgba, TextureFilter filter)
    {
        ArgumentNullException.ThrowIfNull(rgba);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.Length % 4 != 0 || (long)width * height != rgba.Length / 4)
            throw new ArgumentException("Supply exactly four bytes per pixel in RGBA order.", nameof(rgba));
        if (filter is not (TextureFilter.Linear or TextureFilter.Nearest))
            throw new ArgumentOutOfRangeException(nameof(filter));

        _window = window;
        Width = width;
        Height = height;
        window.RequireGraphicsContext();
        int limit = GL.GetInteger(GetPName.MaxTextureSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, limit);
        Upload(rgba, filter);
    }

    /// <summary>Replace all pixels on the graphics thread without reallocating texture storage.</summary>
    public void Update(byte[] rgba)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        ArgumentNullException.ThrowIfNull(rgba);
        if (rgba.Length != Width * Height * 4)
            throw new ArgumentException("Supply exactly four bytes per pixel in RGBA order.", nameof(rgba));
        _window.RequireGraphicsContext();
        Upload(rgba, null);
    }

    private void Upload(byte[] rgba, TextureFilter? filter)
    {
        // A bound unpack buffer would turn the managed pointer into a buffer offset.
        int binding = GL.GetInteger(GetPName.TextureBinding2D);
        int buffer = GL.GetInteger(GetPName.PixelUnpackBufferBinding);
        int alignment = GL.GetInteger(GetPName.UnpackAlignment);
        int rowLength = GL.GetInteger(GetPName.UnpackRowLength);
        int rows = GL.GetInteger(GetPName.UnpackSkipRows);
        int pixels = GL.GetInteger(GetPName.UnpackSkipPixels);
        try
        {
            if (filter.HasValue)
                _handle = GL.GenTexture();
            if (_handle == 0)
                throw new InvalidOperationException("OpenGL could not allocate a texture.");

            const TextureTarget target = TextureTarget.Texture2D;
            GL.BindTexture(target, _handle);
            GL.BindBuffer(BufferTarget.PixelUnpackBuffer, 0);
            GL.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
            GL.PixelStore(PixelStoreParameter.UnpackRowLength, 0);
            GL.PixelStore(PixelStoreParameter.UnpackSkipRows, 0);
            GL.PixelStore(PixelStoreParameter.UnpackSkipPixels, 0);
            if (!filter.HasValue)
            {
                GL.TexSubImage2D(target, 0, 0, 0, Width, Height, PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
                return;
            }
            GL.TexImage2D(target, 0, PixelInternalFormat.Rgba8, Width, Height, 0,
                PixelFormat.Rgba, PixelType.UnsignedByte, rgba);
            GL.GetTexLevelParameter(target, 0, GetTextureParameter.TextureWidth, out int actual);
            if (actual != Width)
                throw new InvalidOperationException($"OpenGL could not upload a {Width} by {Height} texture.");

            bool linear = filter == TextureFilter.Linear;
            GL.TexParameter(target, TextureParameterName.TextureMinFilter,
                linear ? (int)TextureMinFilter.Linear : (int)TextureMinFilter.Nearest);
            GL.TexParameter(target, TextureParameterName.TextureMagFilter,
                linear ? (int)TextureMagFilter.Linear : (int)TextureMagFilter.Nearest);
            GL.TexParameter(target, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(target, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        }
        catch when (filter.HasValue)
        {
            Dispose();
            throw;
        }
        finally
        {
            GL.PixelStore(PixelStoreParameter.UnpackAlignment, alignment);
            GL.PixelStore(PixelStoreParameter.UnpackRowLength, rowLength);
            GL.PixelStore(PixelStoreParameter.UnpackSkipRows, rows);
            GL.PixelStore(PixelStoreParameter.UnpackSkipPixels, pixels);
            GL.BindBuffer(BufferTarget.PixelUnpackBuffer, buffer);
            GL.BindTexture(TextureTarget.Texture2D, binding);
        }
    }

    internal void Bind(WindowApplication window, int unit)
    {
        ObjectDisposedException.ThrowIf(_handle == 0, this);
        if (_window != window)
            throw new InvalidOperationException("The texture and shader must belong to the same window.");

        var previous = (TextureUnit)GL.GetInteger(GetPName.ActiveTexture);
        GL.ActiveTexture(TextureUnit.Texture0 + unit);
        GL.BindTexture(TextureTarget.Texture2D, _handle);
        GL.ActiveTexture(previous);
    }

    /// <summary>Release the texture on its creating window's thread before context destruction.</summary>
    public void Dispose()
    {
        if (_handle == 0)
            return;
        _window.RequireGraphicsContext();
        GL.DeleteTexture(_handle);
        _handle = 0;
    }
}
