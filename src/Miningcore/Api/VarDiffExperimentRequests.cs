using Miningcore.VarDiff;

namespace Miningcore.Api;

public sealed class UpdateVarDiffExperimentProfilesRequest
{
    public VarDiffSamplingProfile Baseline { get; set; }
    public VarDiffSamplingProfile Candidate { get; set; }
}

public sealed class AssignVarDiffExperimentWorkerRequest
{
    public string Miner { get; set; }
    public string Worker { get; set; }
    public string Profile { get; set; }
}
