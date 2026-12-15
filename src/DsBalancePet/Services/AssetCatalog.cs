using DsBalancePet.Models;

namespace DsBalancePet.Services;

public static class AssetCatalog
{
    // Actual GIF durations: success 840 ms, click 630 ms, balance_down 1140 ms, balance_up 1290 ms.
    // Transient durations give each one-shot GIF a small buffer so it plays one full cycle.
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
}
