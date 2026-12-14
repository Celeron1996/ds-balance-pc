namespace DsBalancePet.Models;

public enum PetStatus
{
    Loading,
    Normal,
    Low,
    Error
}

public enum PetAnimationState
{
    Idle,
    Thinking,
    Low,
    Error,
    Success,
    Click
}

public sealed record PetViewState(PetStatus Status, PetAnimationState Animation);
