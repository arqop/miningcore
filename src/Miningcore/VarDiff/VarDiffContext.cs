using CircularBuffer;
using Miningcore.Configuration;

namespace Miningcore.VarDiff;

public readonly record struct VarDiffSample(double ElapsedSeconds, double Difficulty);

public class VarDiffContext
{
    public VarDiffContext(TimeProvider timeProvider = null)
    {
        TimeProvider = timeProvider ?? System.TimeProvider.System;
        CreatedTimestamp = TimeProvider.GetTimestamp();
        LastRetargetTimestamp = CreatedTimestamp;
    }

    // All timestamps belong to this immutable provider's counter domain.
    public TimeProvider TimeProvider { get; }
    public long CreatedTimestamp { get; }
    public long? LastShareTimestamp { get; internal set; }
    public long LastRetargetTimestamp { get; internal set; }
    // Measured elapsed seconds, never absolute wall-clock timestamps.
    public CircularBuffer<double> TimeBuffer { get; set; }
    // Retained share intervals plus the difficulty assigned to each interval.
    // A/B estimators use this history so old intervals remain comparable across retargets.
    public List<VarDiffSample> EstimatorSamples { get; } = new();
    // Proxy route inactivity is excluded from vardiff timing. Accepted shares
    // received after a pause are kept and folded into the estimator on resume.
    public bool IsRoutePaused { get; internal set; }
    internal long? RoutePausedAtTimestamp { get; set; }
    internal double RoutePausedActiveElapsedSeconds { get; set; }
    internal long RoutePausedShareCount { get; set; }
    internal double RoutePausedShareDifficulty { get; set; }
    // A profile switch starts a fresh experiment window for this connected worker.
    public VarDiffSamplingProfile ActiveSamplingProfile { get; internal set; }
    // UTC assignment metadata for diagnostics. Proof acceptance uses issued work
    // and the worker's independent monotonic assignment lifetime.
    public DateTime? LastUpdate { get; set; }
    public VarDiffConfig Config { get; set; }
}
