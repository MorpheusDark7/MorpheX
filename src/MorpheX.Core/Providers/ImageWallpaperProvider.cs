using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using MorpheX.Core.Desktop;
using MorpheX.Core.Models;
using Serilog;

namespace MorpheX.Core.Providers;

public sealed class ImageWallpaperProvider : IWallpaperProvider
{
    public WallpaperType Type => WallpaperType.Image;

    public IReadOnlyList<string> SupportedExtensions { get; } = new[]
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tiff", ".tif"
    };

    private IntPtr _hostHandle;
    private Bitmap? _scaledBitmap;
    private ColorMatrix? _colorMatrix;
    private bool _disposed;
    private CancellationTokenSource? _repaintCts;
    private string? _currentFilePath;
    private ScalingMode _scaling;

    public WallpaperState State { get; private set; } = WallpaperState.Unloaded;
    public string? ErrorMessage { get; private set; }

    public TimeSpan PlaybackPosition => TimeSpan.Zero;
    public void SetResumePosition(TimeSpan position) {  }

    public Task LoadAsync(WallpaperInfo wallpaper, IntPtr hostHandle,
                           int width, int height, ScalingMode scaling,
                           CancellationToken ct = default)
    {
        State = WallpaperState.Loading;
        _hostHandle = hostHandle;

        try
        {
            using var sourceImage = Image.FromFile(wallpaper.EffectivePath);
            ct.ThrowIfCancellationRequested();

            _currentFilePath = wallpaper.EffectivePath;
            _scaling = scaling;
            _scaledBitmap = ScaleImage(sourceImage, width, height, scaling);

            WallpaperHostWindow.SetPaintHandler(hostHandle, PaintToHdc);

            NativeMethods.InvalidateRect(hostHandle, IntPtr.Zero, false);
            NativeMethods.UpdateWindow(hostHandle);

            State = WallpaperState.Playing;
            Log.Information("ImageProvider loaded and painted: {Path} ({W}x{H} \u2192 {TW}x{TH})",
                wallpaper.EffectivePath, sourceImage.Width, sourceImage.Height, width, height);

            // Windows desktop may repaint over our image (WorkerW has no WS_CLIPCHILDREN).
            // Fire deferred repaints at increasing intervals to ensure the image stays visible
            // after any desktop refresh cycle that follows the initial paint.
            _repaintCts?.Cancel();
            _repaintCts = new CancellationTokenSource();
            _ = RepaintLoopAsync(_repaintCts.Token);
        }
        catch (OutOfMemoryException)
        {
            ErrorMessage = $"Cannot load image (corrupt or unsupported): {wallpaper.EffectivePath}";
            State = WallpaperState.Error;
            Log.Error(ErrorMessage);
            throw new InvalidOperationException(ErrorMessage);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Failed to load image: {ex.Message}";
            State = WallpaperState.Error;
            Log.Error(ex, "ImageProvider load failed");
            throw;
        }

        return Task.CompletedTask;
    }

    public void Pause()
    {
        if (State == WallpaperState.Playing)
            State = WallpaperState.Paused;
    }

    public void Resume()
    {
        if (State == WallpaperState.Paused)
        {
            State = WallpaperState.Playing;
            if (_hostHandle != IntPtr.Zero)
            {
                NativeMethods.InvalidateRect(_hostHandle, IntPtr.Zero, false);
                NativeMethods.UpdateWindow(_hostHandle);
            }
        }
    }

    public void SetVolume(float volume) { }

    /// <summary>Apply a post-processing color matrix (brightness/contrast/saturation). Pass null to clear.</summary>
    public void SetColorMatrix(ColorMatrix? matrix)
    {
        if (matrix == null && _colorMatrix == null) return;
        _colorMatrix = matrix;
        if (_hostHandle != IntPtr.Zero)
        {
            NativeMethods.InvalidateRect(_hostHandle, IntPtr.Zero, false);
            NativeMethods.UpdateWindow(_hostHandle);
        }
    }

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0) return;

        if (State is WallpaperState.Playing or WallpaperState.Paused && _currentFilePath != null && File.Exists(_currentFilePath))
        {
            try
            {
                using var sourceImage = Image.FromFile(_currentFilePath);
                var oldBitmap = _scaledBitmap;
                _scaledBitmap = ScaleImage(sourceImage, width, height, _scaling);
                oldBitmap?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Failed to rescale image during resize");
            }
        }

        if (State is WallpaperState.Playing or WallpaperState.Paused && _hostHandle != IntPtr.Zero)
        {
            NativeMethods.InvalidateRect(_hostHandle, IntPtr.Zero, false);
            NativeMethods.UpdateWindow(_hostHandle);
        }
    }

    public void ApplyScaling(ScalingMode scaling, int width, int height)
    {
        _scaling = scaling;
        Resize(width, height);
    }

    public Task UnloadAsync()
    {
        State = WallpaperState.Stopping;

        _repaintCts?.Cancel();
        _repaintCts = null;

        if (_hostHandle != IntPtr.Zero)
        {
            WallpaperHostWindow.SetPaintHandler(_hostHandle, null);
        }

        _scaledBitmap?.Dispose();
        _scaledBitmap = null;
        _currentFilePath = null;
        _hostHandle = IntPtr.Zero;
        ErrorMessage = null;
        State = WallpaperState.Unloaded;
        return Task.CompletedTask;
    }

    /// <summary>
    /// Fires repeated InvalidateRect calls at increasing intervals after load.
    /// This counteracts Windows repainting over our host window (WorkerW background
    /// flush) which would otherwise leave the image invisible after the first paint.
    /// </summary>
    private async Task RepaintLoopAsync(CancellationToken ct)
    {
        int[] delays = { 250, 800 };
        foreach (var delay in delays)
        {
            try { await Task.Delay(delay, ct); }
            catch (OperationCanceledException) { return; }

            if (ct.IsCancellationRequested || _hostHandle == IntPtr.Zero) return;

            NativeMethods.InvalidateRect(_hostHandle, IntPtr.Zero, false);
            NativeMethods.UpdateWindow(_hostHandle);
            Log.Debug("ImageProvider deferred repaint fired (delay={Delay}ms)", delay);
        }
    }

    private void PaintToHdc(IntPtr hdc)
    {
        if (_scaledBitmap == null || hdc == IntPtr.Zero) return;

        try
        {
            using var graphics = Graphics.FromHdc(hdc);
            graphics.CompositingMode = CompositingMode.SourceCopy;
            graphics.InterpolationMode = InterpolationMode.Default;

            if (_colorMatrix != null)
            {
                using var ia = new ImageAttributes();
                ia.SetColorMatrix(_colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                var destRect = new System.Drawing.Rectangle(0, 0, _scaledBitmap.Width, _scaledBitmap.Height);
                graphics.DrawImage(_scaledBitmap, destRect, 0, 0,
                    _scaledBitmap.Width, _scaledBitmap.Height, GraphicsUnit.Pixel, ia);
            }
            else
            {
                graphics.DrawImage(_scaledBitmap, 0, 0);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to paint image to HDC");
        }
    }

    internal static Bitmap ScaleImage(Image source, int targetWidth, int targetHeight, ScalingMode mode)
    {
        // The scaled frame is composited on opaque black, including transparent sources.
        var target = new Bitmap(targetWidth, targetHeight, PixelFormat.Format24bppRgb);

        using var g = Graphics.FromImage(target);
        g.Clear(Color.Black);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var srcRect = new RectangleF(0, 0, source.Width, source.Height);
        RectangleF destRect;

        switch (mode)
        {
            case ScalingMode.Fill:
            {
                float scale = Math.Max((float)targetWidth / source.Width,
                                       (float)targetHeight / source.Height);
                float scaledW = source.Width * scale;
                float scaledH = source.Height * scale;
                destRect = new RectangleF(
                    (targetWidth - scaledW) / 2f, (targetHeight - scaledH) / 2f,
                    scaledW, scaledH);
                break;
            }
            case ScalingMode.Fit:
            {
                float scale = Math.Min((float)targetWidth / source.Width,
                                       (float)targetHeight / source.Height);
                float scaledW = source.Width * scale;
                float scaledH = source.Height * scale;
                destRect = new RectangleF(
                    (targetWidth - scaledW) / 2f, (targetHeight - scaledH) / 2f,
                    scaledW, scaledH);
                break;
            }
            case ScalingMode.Stretch:
                destRect = new RectangleF(0, 0, targetWidth, targetHeight);
                break;
            case ScalingMode.Center:
                destRect = new RectangleF(
                    (targetWidth - source.Width) / 2f, (targetHeight - source.Height) / 2f,
                    source.Width, source.Height);
                break;
            default:
                destRect = new RectangleF(0, 0, targetWidth, targetHeight);
                break;
        }

        g.DrawImage(source, destRect, srcRect, GraphicsUnit.Pixel);
        return target;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _repaintCts?.Cancel();
        _repaintCts = null;

        if (_hostHandle != IntPtr.Zero)
        {
            WallpaperHostWindow.SetPaintHandler(_hostHandle, null);
        }

        _scaledBitmap?.Dispose();
        _scaledBitmap = null;
        _currentFilePath = null;
    }
}
