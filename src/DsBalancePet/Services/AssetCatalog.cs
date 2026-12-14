using DsBalancePet.Models;

namespace DsBalancePet.Services;

public static class AssetCatalog
{
    // Actual GIF durations are ~840 ms (success.gif) and ~630 ms (click.gif).
    public const int SuccessDurationMs = 900;
    public const int ClickDurationMs = 720;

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
        _ => "idle.gif"
    };
}
