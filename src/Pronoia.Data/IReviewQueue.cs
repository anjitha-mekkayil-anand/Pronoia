using Pronoia.Core;

namespace Pronoia.Data;

/// <summary>
/// Read side of the human review queue — used by the dashboard only.
/// Kept separate from IReviewStore so the MCP layer stays write-only.
/// </summary>
public interface IReviewQueue
{
    Task<IReadOnlyList<ReviewItem>> GetPendingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ReviewItem>> GetRecentAsync(int limit = 20, CancellationToken ct = default);
    Task UpdateDecisionAsync(long id, string decision, string? notes, CancellationToken ct = default);
}
