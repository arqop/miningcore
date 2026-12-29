using System.Collections.Concurrent;

namespace Miningcore.VarDiff;

public enum VarDiffExperimentProfileName
{
    Baseline,
    Candidate
}

public sealed record VarDiffSamplingProfile(int SampleCount, double HalfLifeShares)
{
    public const int MinimumSampleCount = 2;
    public const int MaximumSampleCount = 256;
    public const double MaximumHalfLifeShares = 1000;

    public void Validate()
    {
        if(SampleCount is < MinimumSampleCount or > MaximumSampleCount)
            throw new ArgumentOutOfRangeException(nameof(SampleCount),
                $"Sample count must be between {MinimumSampleCount} and {MaximumSampleCount}.");

        if(!double.IsFinite(HalfLifeShares) || HalfLifeShares < 0 || HalfLifeShares > MaximumHalfLifeShares)
            throw new ArgumentOutOfRangeException(nameof(HalfLifeShares),
                $"Half-life must be between 0 and {MaximumHalfLifeShares} shares. Zero uses uniform weighting.");
    }
}

public sealed record VarDiffWorkerAssignment(
    string Miner,
    string Worker,
    VarDiffExperimentProfileName Profile);

public sealed record VarDiffExperimentSnapshot(
    VarDiffSamplingProfile Baseline,
    VarDiffSamplingProfile Candidate,
    IReadOnlyList<VarDiffWorkerAssignment> Assignments);

/// <summary>
/// Runtime A/B profiles for per-worker VarDiff sampling. Updates are visible to
/// already connected workers on their next share or idle retarget pass.
/// </summary>
public sealed class VarDiffExperimentManager
{
    private readonly ConcurrentDictionary<Scope, ScopeState> states = new();

    public VarDiffSamplingProfile Resolve(string poolId, int port, string miner, string worker)
    {
        var state = GetState(poolId, port);
        lock(state.Sync)
        {
            if(!string.IsNullOrEmpty(miner) && state.Assignments.TryGetValue(new WorkerIdentity(miner, worker ?? string.Empty), out var profile) &&
               profile == VarDiffExperimentProfileName.Candidate)
                return state.Candidate;

            return state.Baseline;
        }
    }

    public VarDiffExperimentSnapshot Get(string poolId, int port)
    {
        var state = GetState(poolId, port);
        lock(state.Sync)
        {
            var assignments = state.Assignments
                .Select(pair => new VarDiffWorkerAssignment(pair.Key.Miner, pair.Key.Worker, pair.Value))
                .OrderBy(item => item.Miner, StringComparer.Ordinal)
                .ThenBy(item => item.Worker, StringComparer.Ordinal)
                .ToArray();

            return new VarDiffExperimentSnapshot(state.Baseline, state.Candidate, assignments);
        }
    }

    public VarDiffExperimentSnapshot SetProfiles(string poolId, int port,
        VarDiffSamplingProfile baseline, VarDiffSamplingProfile candidate)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(candidate);
        baseline.Validate();
        candidate.Validate();

        var state = GetState(poolId, port);
        lock(state.Sync)
        {
            state.Baseline = baseline;
            state.Candidate = candidate;
        }

        return Get(poolId, port);
    }

    public VarDiffExperimentSnapshot Assign(string poolId, int port, string miner, string worker,
        VarDiffExperimentProfileName profile)
    {
        ValidateIdentity(miner, worker);
        if(!Enum.IsDefined(profile))
            throw new ArgumentOutOfRangeException(nameof(profile));

        var state = GetState(poolId, port);
        lock(state.Sync)
            state.Assignments[new WorkerIdentity(miner, worker)] = profile;

        return Get(poolId, port);
    }

    public VarDiffExperimentSnapshot RemoveAssignment(string poolId, int port, string miner, string worker)
    {
        ValidateIdentity(miner, worker);
        var state = GetState(poolId, port);
        lock(state.Sync)
            state.Assignments.Remove(new WorkerIdentity(miner, worker));

        return Get(poolId, port);
    }

    public static bool TryParseProfileName(string value, out VarDiffExperimentProfileName profile) =>
        Enum.TryParse(value, ignoreCase: true, out profile) && Enum.IsDefined(profile);

    private ScopeState GetState(string poolId, int port)
    {
        if(string.IsNullOrWhiteSpace(poolId))
            throw new ArgumentException("Pool id is required.", nameof(poolId));
        if(port is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        return states.GetOrAdd(new Scope(poolId, port), static _ => new ScopeState());
    }

    private static void ValidateIdentity(string miner, string worker)
    {
        if(string.IsNullOrWhiteSpace(miner))
            throw new ArgumentException("Miner address is required.", nameof(miner));
        if(string.IsNullOrWhiteSpace(worker))
            throw new ArgumentException("Worker name is required.", nameof(worker));
    }

    private readonly record struct Scope(string PoolId, int Port);
    private readonly record struct WorkerIdentity(string Miner, string Worker);

    private sealed class ScopeState
    {
        public object Sync { get; } = new();
        public VarDiffSamplingProfile Baseline { get; set; } = new(30, 10);
        public VarDiffSamplingProfile Candidate { get; set; } = new(30, 10);
        public Dictionary<WorkerIdentity, VarDiffExperimentProfileName> Assignments { get; } = new();
    }
}