namespace Pronoia.Agent;

public record DiagnosisResult(
    string MachineId,
    string Diagnosis,
    string PredictedTrajectory,
    string RecommendedAction,
    string Urgency,
    bool FlaggedForReview,
    string Severity,
    DateTimeOffset Timestamp
);
