namespace Pronoia.Core;

/// <summary>
/// The kinds of signal Pronoia monitors. Kept deliberately small for the first
/// machine type (a centrifugal pump); extend as the fleet grows.
/// </summary>
public enum SensorType
{
    Temperature,
    Vibration,
    Current
}
