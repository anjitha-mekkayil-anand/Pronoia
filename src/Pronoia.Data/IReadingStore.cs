using Pronoia.Core;

namespace Pronoia.Data;

/// <summary>
/// Persistence for sensor readings. Kept narrow on purpose — the simulator writes,
/// and (in a later phase) the change-detector and agent read history back.
/// </summary>
public interface IReadingStore
{
    Task InitializeAsync(CancellationToken ct = default);

    Task SaveAsync(Reading reading, CancellationToken ct = default);

    Task<long> CountAsync(CancellationToken ct = default);

    /// <summary>Most recent readings for one sensor on one machine, newest first.</summary>
    Task<IReadOnlyList<Reading>> GetRecentAsync(
        string machineId, SensorType sensorType, int limit, CancellationToken ct = default);
}
