namespace Pronoia.Data;

/// <summary>
/// Write side of the human review queue. Kept separate from IReadingStore
/// so the read path stays narrow and the MCP layer can depend on only what it needs.
/// </summary>
public interface IReviewStore
{
    Task FlagForReviewAsync(string machineId, string reason, string severity, CancellationToken ct = default);
    Task RecordRecommendedActionAsync(string machineId, string action, string urgency, CancellationToken ct = default);
}
