namespace Pronoia.Core;

/// <summary>
/// A single sensor reading. This is the atomic unit Pronoia stores and, later,
/// reasons over. The trend across many of these — not any one value — is what
/// matters.
/// </summary>
public sealed record Reading(
    string MachineId,
    SensorType SensorType,
    double Value,
    string Unit,
    DateTimeOffset Timestamp);
