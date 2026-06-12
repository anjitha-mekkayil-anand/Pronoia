namespace Pronoia.Core;

/// <summary>
/// One entry in the human review queue — a machine flagged by the agent,
/// enriched with the recommended action, awaiting an operator decision.
/// </summary>
public sealed record ReviewItem(
    long Id,
    string MachineId,
    string Reason,
    string Severity,
    DateTimeOffset FlaggedAt,
    string Status,
    string? RecommendedAction,
    string? Urgency,
    string? Notes,
    DateTimeOffset? DecidedAt);
