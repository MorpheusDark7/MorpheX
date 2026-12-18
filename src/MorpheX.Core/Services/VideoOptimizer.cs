using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace MorpheX.Core.Services;

internal record VideoSize(uint Width, uint Height, uint Numerator, uint Denominator)
{
    public double Fps => Numerator / (double)Math.Max(1u, Denominator);
    public override string ToString() => $"{Width} × {Height} · {Fps:0.##} fps";

    public VideoSize Limit(uint height)
    {
        // Fit landscape and portrait clips into the same pixel budget without upscaling.
        double scale = Math.Min(1, Math.Min(height / (double)Math.Min(Width, Height),
            height * 16.0 / (9 * Math.Max(Width, Height))));
        if (scale == 1 && Fps <= 30) return this;
        uint Even(uint dim) => Math.Min(dim & ~1u, Math.Max(2, (uint)Math.Round(dim * scale / 2) * 2));
        return new(Even(Width), Even(Height), Fps > 30 ? 30 : Numerator, Fps > 30 ? 1 : Denominator);
    }
}

internal static class VideoOptimizer
{
    public static async Task<VideoSize> InspectAsync(string path)
    {
        var source = await StorageFile.GetFileFromPathAsync(path);
        var profile = await MediaEncodingProfile.CreateFromFileAsync(source);
        var v = profile.Video;
        if (v == null || v.Width < 2 || v.Height < 2 || v.FrameRate.Denominator == 0 || v.FrameRate.Numerator == 0)
            throw new NotSupportedException("Windows could not determine the video size or frame rate.");
        return new(v.Width, v.Height, v.FrameRate.Numerator, v.FrameRate.Denominator);
    }

    public static async Task EncodeAsync(string path, string destination, VideoSize target,
        IProgress<double> progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var source = await StorageFile.GetFileFromPathAsync(path);
        var input = await MediaEncodingProfile.CreateFromFileAsync(source);
        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
        if (input.Audio == null) profile.Audio = null;
        var video = profile.Video;
        video.Width = target.Width;
        video.Height = target.Height;
        video.Bitrate = Math.Clamp(target.Width * target.Height * 4, 500_000u, 8_000_000u);
        video.FrameRate.Numerator = target.Numerator;
        video.FrameRate.Denominator = target.Denominator;
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(destination)!);
        var output = await folder.CreateFileAsync(Path.GetFileName(destination), CreationCollisionOption.FailIfExists);
        try
        {
            var encoder = new MediaTranscoder { HardwareAccelerationEnabled = true, AlwaysReencode = true };
            var job = await encoder.PrepareFileTranscodeAsync(source, output, profile);
            if (!job.CanTranscode) throw new NotSupportedException(job.FailureReason.ToString());
            token.ThrowIfCancellationRequested();
            await job.TranscodeAsync().AsTask(token, progress);
            token.ThrowIfCancellationRequested();
            var actual = await InspectAsync(destination);
            if (actual.Width != target.Width || actual.Height != target.Height || actual.Fps > 30.1)
                throw new InvalidDataException("Unexpected output size or frame rate.");
        }
        catch
        {
            File.Delete(destination);
            throw;
        }
    }
}
