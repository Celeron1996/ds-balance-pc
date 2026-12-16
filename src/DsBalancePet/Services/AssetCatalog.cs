using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using DsBalancePet.Models;

namespace DsBalancePet.Services;

/// <summary>
/// Resolved GIF source: for custom GIFs <see cref="Location"/> is an absolute file path;
/// for embedded defaults it is the default GIF file name (relative to assets/).
/// </summary>
public readonly record struct GifSource(string Location, string Key, bool IsCustom);

public static class AssetCatalog
{
    // Built-in default GIF durations (actual): success 840 ms, click 630 ms,
    // balance_down 1140 ms, balance_up 1290 ms. Transient durations add a small
    // buffer so each one-shot GIF plays one full cycle before reverting to the base state.
    public const int SuccessDurationMs = 900;
    public const int ClickDurationMs = 720;
    public const int BalanceDownDurationMs = 1250;
    public const int BalanceUpDurationMs = 1450;

    public static Uri GifUri(PetAnimationState state)
        => new($"pack://application:,,,/DsBalancePet;component/assets/{GifFileName(state)}", UriKind.Absolute);

    public static Uri IconUri => new("pack://application:,,,/DsBalancePet;component/assets/app.ico", UriKind.Absolute);

    public static string GifFileName(PetAnimationState state) => state switch
    {
        PetAnimationState.Idle => "idle.gif",
        PetAnimationState.Thinking => "thinking.gif",
        PetAnimationState.Low => "low.gif",
        PetAnimationState.Error => "error.gif",
        PetAnimationState.Success => "success.gif",
        PetAnimationState.Click => "click.gif",
        PetAnimationState.BalanceDown => "balance_down.gif",
        PetAnimationState.BalanceUp => "balance_up.gif",
        _ => "idle.gif"
    };

    /// <summary>
    /// Returns the raw custom GIF path configured for a state, even if the file does not exist
    /// anymore. Used by the settings UI to show a configured but missing file.
    /// </summary>
    public static string? GetConfiguredCustomGif(AppConfig? config, PetAnimationState state)
    {
        if (config?.CustomGifs == null) return null;

        var key = state.ToString();
        if (config.CustomGifs.TryGetValue(key, out var exact) && !string.IsNullOrWhiteSpace(exact))
            return exact.Trim();

        foreach (var pair in config.CustomGifs)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(pair.Value))
                return pair.Value.Trim();
        }
        return null;
    }

    /// <summary>
    /// Returns the configured custom GIF path only when the file currently exists on disk;
    /// otherwise null, meaning the embedded default GIF should be used.
    /// </summary>
    public static string? GetUsableCustomGifPath(AppConfig? config, PetAnimationState state)
    {
        var path = GetConfiguredCustomGif(config, state);
        return path != null && HasGifSignature(path) ? path : null;
    }

    private static bool HasGifSignature(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var header = new byte[6];
            if (stream.Read(header, 0, header.Length) != header.Length) return false;
            var signature = Encoding.ASCII.GetString(header);
            return signature is "GIF87a" or "GIF89a";
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static GifSource ResolveGifSource(AppConfig? config, PetAnimationState state)
    {
        var customPath = GetUsableCustomGifPath(config, state);
        if (customPath != null)
            return new GifSource(customPath, "file:" + customPath, true);

        var defaultFile = GifFileName(state);
        return new GifSource(defaultFile, "pack:" + defaultFile, false);
    }

    /// <summary>
    /// Playback duration for a one-shot transient animation. Custom GIFs use their own
    /// total frame duration (plus a small buffer, clamped to 0.35-10 s); defaults use the
    /// constants above.
    /// </summary>
    public static int GetTransientDurationMs(AppConfig? config, PetAnimationState state)
    {
        var customPath = GetUsableCustomGifPath(config, state);
        if (customPath != null && TryGetGifDurationMs(customPath, out var durationMs) && durationMs > 0)
            return Math.Clamp(durationMs + 120, 350, 10_000);

        return DefaultTransientDurationMs(state);
    }

    public static int DefaultTransientDurationMs(PetAnimationState state) => state switch
    {
        PetAnimationState.Click => ClickDurationMs,
        PetAnimationState.BalanceDown => BalanceDownDurationMs,
        PetAnimationState.BalanceUp => BalanceUpDurationMs,
        _ => SuccessDurationMs
    };

    public static bool IsValidGifFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var header = new byte[6];
            if (stream.Read(header, 0, header.Length) != header.Length) return false;

            var signature = Encoding.ASCII.GetString(header);
            if (signature != "GIF87a" && signature != "GIF89a") return false;

            stream.Position = 0;
            var decoder = GifBitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            return decoder.Frames.Count > 0 &&
                   decoder.Frames[0].PixelWidth > 0 &&
                   decoder.Frames[0].PixelHeight > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Reads the total frame delay of a GIF file in milliseconds using GDI+ metadata (property 0x5100).
    /// GIFs without frame delays fall back to frameCount * 33 ms.
    /// </summary>
    public static bool TryGetGifDurationMs(string? path, out int durationMs)
    {
        durationMs = 0;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var image = System.Drawing.Image.FromStream(stream);
            if (image.FrameDimensionsList == null || image.FrameDimensionsList.Length == 0) return false;

            var dimension = new System.Drawing.Imaging.FrameDimension(image.FrameDimensionsList[0]);
            var frameCount = image.GetFrameCount(dimension);
            if (frameCount <= 0) return false;

            var total = 0;
            try
            {
                var delayProperty = image.GetPropertyItem(0x5100);
                if (delayProperty?.Value != null)
                {
                    for (var i = 0; i + 3 < delayProperty.Value.Length; i += 4)
                    {
                        var delayCentiseconds = BitConverter.ToInt32(delayProperty.Value, i);
                        if (delayCentiseconds > 0) total += delayCentiseconds * 10;
                    }
                }
            }
            catch (ArgumentException)
            {
                // Property 0x5100 is missing; fall back to a 30 fps estimate below.
            }

            if (total <= 0) total = frameCount * 33;
            if (total <= 0) return false;

            durationMs = total;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
