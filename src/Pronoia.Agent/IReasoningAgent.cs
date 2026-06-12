namespace Pronoia.Agent;

public interface IReasoningAgent
{
    Task<DiagnosisResult> AnalyseMachineAsync(string machineId, CancellationToken ct = default);
}
