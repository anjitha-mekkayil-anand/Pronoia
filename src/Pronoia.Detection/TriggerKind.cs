namespace Pronoia.Detection;

/// <summary>
/// What the change-detector saw. Ordered by severity so the highest across a
/// machine's sensors can be taken with a simple Max.
/// </summary>
public enum TriggerKind
{
    Normal = 0,
    Drift = 1,   // sustained move away from baseline, still inside the normal range
    Breach = 2   // recent average outside the normal range
}
