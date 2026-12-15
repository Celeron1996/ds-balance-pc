namespace DsBalancePet.Models;

public enum BubbleRowKind
{
    KeyValue,
    Warning,
    Note,
    Link
}

public sealed record BubbleRow(string Label, string Value, BubbleRowKind Kind = BubbleRowKind.KeyValue, bool Warn = false);

public sealed record BubbleContent(string Title, IReadOnlyList<BubbleRow> Rows);
