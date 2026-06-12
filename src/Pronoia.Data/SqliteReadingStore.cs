using Microsoft.Data.Sqlite;
using Pronoia.Core;

namespace Pronoia.Data;

/// <summary>
/// SQLite-backed reading store. Microsoft.Data.Sqlite (not EF Core) is deliberate
/// here: the write path is a high-frequency stream of simple inserts, so the
/// lighter, lower-level provider keeps the dependency surface small and the intent
/// obvious. Revisit if the query side grows (dashboard, aggregations).
///
/// A single connection is held open for the process lifetime and guarded by a
/// semaphore, since the simulator writes sequentially from one background loop.
/// </summary>
public sealed class SqliteReadingStore : IReadingStore, IReviewStore, IReviewQueue, IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SqliteReadingStore(string connectionString)
    {
        _connection = new SqliteConnection(connectionString);
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await _connection.OpenAsync(ct);

        var cmd = _connection.CreateCommand();
        cmd.CommandText =
            """
            CREATE TABLE IF NOT EXISTS readings (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                machine_id   TEXT    NOT NULL,
                sensor_type  TEXT    NOT NULL,
                value        REAL    NOT NULL,
                unit         TEXT    NOT NULL,
                timestamp    TEXT    NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_readings_machine_sensor_ts
                ON readings (machine_id, sensor_type, timestamp);

            CREATE TABLE IF NOT EXISTS review_queue (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                machine_id  TEXT    NOT NULL,
                reason      TEXT    NOT NULL,
                severity    TEXT    NOT NULL,
                flagged_at  TEXT    NOT NULL,
                status      TEXT    NOT NULL DEFAULT 'pending'
            );

            CREATE TABLE IF NOT EXISTS action_recommendations (
                id               INTEGER PRIMARY KEY AUTOINCREMENT,
                machine_id       TEXT    NOT NULL,
                action           TEXT    NOT NULL,
                urgency          TEXT    NOT NULL,
                recommended_at   TEXT    NOT NULL
            );
            """;
        await cmd.ExecuteNonQueryAsync(ct);

        // Schema migrations — safe to run on every startup (ALTER TABLE ignores existing columns via try/catch)
        foreach (var migration in new[]
        {
            "ALTER TABLE review_queue ADD COLUMN notes TEXT",
            "ALTER TABLE review_queue ADD COLUMN decided_at TEXT",
            "PRAGMA journal_mode=WAL"
        })
        {
            try
            {
                var m = _connection.CreateCommand();
                m.CommandText = migration;
                await m.ExecuteNonQueryAsync(ct);
            }
            catch (SqliteException) { /* column already exists — safe to ignore */ }
        }
    }

    public async Task SaveAsync(Reading reading, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText =
                """
                INSERT INTO readings (machine_id, sensor_type, value, unit, timestamp)
                VALUES ($machine, $sensor, $value, $unit, $ts);
                """;
            cmd.Parameters.AddWithValue("$machine", reading.MachineId);
            cmd.Parameters.AddWithValue("$sensor", reading.SensorType.ToString());
            cmd.Parameters.AddWithValue("$value", reading.Value);
            cmd.Parameters.AddWithValue("$unit", reading.Unit);
            cmd.Parameters.AddWithValue("$ts", reading.Timestamp.ToString("O"));
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<long> CountAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM readings;";
            return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<Reading>> GetRecentAsync(
        string machineId, SensorType sensorType, int limit, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText =
                """
                SELECT machine_id, sensor_type, value, unit, timestamp
                FROM readings
                WHERE machine_id = $machine AND sensor_type = $sensor
                ORDER BY timestamp DESC, id DESC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$machine", machineId);
            cmd.Parameters.AddWithValue("$sensor", sensorType.ToString());
            cmd.Parameters.AddWithValue("$limit", limit);

            var results = new List<Reading>(limit);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                results.Add(new Reading(
                    reader.GetString(0),
                    Enum.Parse<SensorType>(reader.GetString(1)),
                    reader.GetDouble(2),
                    reader.GetString(3),
                    DateTimeOffset.Parse(reader.GetString(4))));
            }
            return results;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task FlagForReviewAsync(string machineId, string reason, string severity, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText =
                """
                INSERT INTO review_queue (machine_id, reason, severity, flagged_at)
                VALUES ($machine, $reason, $severity, $ts);
                """;
            cmd.Parameters.AddWithValue("$machine", machineId);
            cmd.Parameters.AddWithValue("$reason", reason);
            cmd.Parameters.AddWithValue("$severity", severity);
            cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToString("O"));
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RecordRecommendedActionAsync(string machineId, string action, string urgency, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText =
                """
                INSERT INTO action_recommendations (machine_id, action, urgency, recommended_at)
                VALUES ($machine, $action, $urgency, $ts);
                """;
            cmd.Parameters.AddWithValue("$machine", machineId);
            cmd.Parameters.AddWithValue("$action", action);
            cmd.Parameters.AddWithValue("$urgency", urgency);
            cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToString("O"));
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<ReviewItem>> GetPendingAsync(CancellationToken ct = default)
        => await QueryReviewItemsAsync("WHERE rq.status = 'pending' ORDER BY rq.flagged_at DESC", ct);

    public async Task<IReadOnlyList<ReviewItem>> GetRecentAsync(int limit = 20, CancellationToken ct = default)
        => await QueryReviewItemsAsync($"ORDER BY rq.flagged_at DESC LIMIT {limit}", ct);

    private async Task<IReadOnlyList<ReviewItem>> QueryReviewItemsAsync(string clause, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText =
                $"""
                SELECT rq.id, rq.machine_id, rq.reason, rq.severity, rq.flagged_at,
                       rq.status, ar.action, ar.urgency, rq.notes, rq.decided_at
                FROM review_queue rq
                LEFT JOIN action_recommendations ar ON ar.machine_id = rq.machine_id
                    AND ar.recommended_at = (
                        SELECT MAX(recommended_at) FROM action_recommendations
                        WHERE machine_id = rq.machine_id
                    )
                {clause};
                """;

            var results = new List<ReviewItem>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                results.Add(new ReviewItem(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    DateTimeOffset.Parse(reader.GetString(4)),
                    reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.IsDBNull(8) ? null : reader.GetString(8),
                    reader.IsDBNull(9) ? null : DateTimeOffset.Parse(reader.GetString(9))));
            }
            return results;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateDecisionAsync(long id, string decision, string? notes, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var cmd = _connection.CreateCommand();
            cmd.CommandText =
                """
                UPDATE review_queue
                SET status = $status, notes = $notes, decided_at = $ts
                WHERE id = $id;
                """;
            cmd.Parameters.AddWithValue("$status", decision);
            cmd.Parameters.AddWithValue("$notes", notes ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("$ts", DateTimeOffset.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("$id", id);
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        _gate.Dispose();
    }
}
