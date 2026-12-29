using CircularBuffer;
using Miningcore.Configuration;
using Miningcore.Mining;
using Miningcore.Time;

namespace Miningcore.VarDiff;

public static class VarDiffManager
{
    private const int BufferSize = 10;
    private const int MaximumEstimatorHistory = VarDiffSamplingProfile.MaximumSampleCount;
    private const double MinimumWindow = 0.001;

    public static double? Update(WorkerContextBase context, VarDiffConfig options, IMasterClock clock,
        double protocolMaximum = double.MaxValue, CancellationToken ct = default,
        VarDiffSamplingProfile samplingProfile = null)
    {
        var ctx = context.VarDiff;
        if(ctx == null || options == null)
            return null;

        try
        {
            Monitor.Enter(ctx);
            ct.ThrowIfCancellationRequested();
            if(!ReferenceEquals(ctx, context.VarDiff))
                return null;
            var ts = ctx.TimeProvider.GetTimestamp();
            var difficulty = context.Difficulty;
            PrepareEstimatorProfile(ctx, samplingProfile);

            // Keep a late accepted share from a route that has just paused. Its
            // active interval is folded into the estimator when the route resumes.
            if(ctx.IsRoutePaused)
            {
                if(ctx.RoutePausedShareCount < long.MaxValue)
                    ctx.RoutePausedShareCount++;
                ctx.RoutePausedShareDifficulty = difficulty;
                return null;
            }

            if(ctx.LastShareTimestamp.HasValue)
            {
                if(RebaseInvalidTiming(ctx, ts, ctx.LastShareTimestamp.Value))
                    return null;
                var timeDelta = ElapsedSeconds(ctx, ctx.LastShareTimestamp.Value, ts);

                double avg;
                int sampleCount;
                if(samplingProfile == null)
                {
                    ctx.TimeBuffer ??= new CircularBuffer<double>(BufferSize);
                    var timeTotal = ctx.TimeBuffer.Sum() + timeDelta;
                    sampleCount = ctx.TimeBuffer.Size + 1;
                    avg = timeTotal / sampleCount;
                    ctx.TimeBuffer.PushBack(timeDelta);
                }
                else
                {
                    if(!IsValid(samplingProfile))
                        return null;
                    ctx.EstimatorSamples.Add(new VarDiffSample(timeDelta, difficulty));
                    TrimEstimatorHistory(ctx);
                    (avg, sampleCount) = CalculateAverageInterval(ctx.EstimatorSamples, difficulty, samplingProfile);
                }
                ctx.LastShareTimestamp = ts;

                var minDiff = Math.Max(options.MinDiff, context.MinimumVarDiffDifficulty);
                var maxDiff = Math.Min(options.MaxDiff ?? protocolMaximum, protocolMaximum);
                if(!double.IsFinite(maxDiff) || maxDiff <= 0)
                    return null;
                maxDiff = Math.Min(maxDiff, context.MaximumDifficulty);
                if(context.RequiresIntegerDifficulty)
                {
                    minDiff = Math.Ceiling(minDiff);
                    maxDiff = Math.Floor(maxDiff);
                }
                if(minDiff > maxDiff)
                    return null;

                var variance = options.TargetTime * (options.VariancePercent / 100.0);
                var tMin = options.TargetTime - variance;
                var tMax = options.TargetTime + variance;
                if(ElapsedSeconds(ctx, ctx.LastRetargetTimestamp, ts) < options.RetargetTime ||
                   avg >= tMin && avg <= tMax)
                    return null;

                var sampleCapacity = samplingProfile?.SampleCount ?? BufferSize;
                if(TryCalculateDifficulty(difficulty, options.TargetTime, avg, sampleCount, maxDiff,
                       options.RetargetFraction, out var newDiff, sampleCapacity) &&
                   TryApplyNewDiff(ref newDiff, difficulty, minDiff, maxDiff, ts, ctx, options, clock,
                       context.RequiresIntegerDifficulty))
                {
                    // The uniform Baseline retains the old reset-after-retarget behavior.
                    // Candidate keeps difficulty-normalized history across retargets.
                    if(samplingProfile != null && samplingProfile.HalfLifeShares <= 0)
                        ctx.EstimatorSamples.Clear();
                    return newDiff;
                }
            }
            else
            {
                ctx.LastRetargetTimestamp = ts;
                ctx.LastShareTimestamp = ts;
            }
        }
        finally
        {
            Monitor.Exit(ctx);
        }

        return null;
    }

    public static double? IdleUpdate(WorkerContextBase context, VarDiffConfig options, IMasterClock clock,
        double protocolMaximum = double.MaxValue, CancellationToken ct = default,
        VarDiffSamplingProfile samplingProfile = null)
    {
        var ctx = context.VarDiff;
        if(ctx == null || options == null)
            return null;
        if(!Monitor.TryEnter(ctx))
            return null;

        try
        {
            ct.ThrowIfCancellationRequested();
            if(!ReferenceEquals(ctx, context.VarDiff))
                return null;
            if(ctx.IsRoutePaused)
                return null;
            var ts = ctx.TimeProvider.GetTimestamp();
            var difficulty = context.Difficulty;
            PrepareEstimatorProfile(ctx, samplingProfile);
            var previousTs = ctx.LastShareTimestamp ?? ctx.CreatedTimestamp;
            if(RebaseInvalidTiming(ctx, ts, previousTs))
                return null;
            var timeDelta = ElapsedSeconds(ctx, previousTs, ts);

            if(timeDelta < options.RetargetTime ||
               ElapsedSeconds(ctx, ctx.LastRetargetTimestamp, ts) < options.RetargetTime)
                return null;

            var minDiff = Math.Max(options.MinDiff, context.MinimumVarDiffDifficulty);
            var maxDiff = Math.Min(options.MaxDiff ?? protocolMaximum, protocolMaximum);
            if(!double.IsFinite(maxDiff) || maxDiff <= 0)
                return null;
            maxDiff = Math.Min(maxDiff, context.MaximumDifficulty);
            if(context.RequiresIntegerDifficulty)
            {
                minDiff = Math.Ceiling(minDiff);
                maxDiff = Math.Floor(maxDiff);
            }
            if(minDiff > maxDiff)
                return null;

            double avg;
            int sampleCount;
            if(samplingProfile == null)
            {
                var timeTotal = (ctx.TimeBuffer?.Sum() ?? 0) + timeDelta;
                sampleCount = (ctx.TimeBuffer?.Size ?? 0) + 1;
                avg = timeTotal / sampleCount;
            }
            else
            {
                if(!IsValid(samplingProfile))
                    return null;
                (avg, sampleCount) = CalculateAverageInterval(ctx.EstimatorSamples, difficulty,
                    samplingProfile, new VarDiffSample(timeDelta, difficulty));
            }

            var sampleCapacity = samplingProfile?.SampleCount ?? BufferSize;
            if(TryCalculateDifficulty(difficulty, options.TargetTime, avg, sampleCount, maxDiff,
                   options.RetargetFraction, out var newDiff, sampleCapacity) &&
               TryApplyNewDiff(ref newDiff, difficulty, minDiff, maxDiff, ts, ctx, options, clock,
                   context.RequiresIntegerDifficulty))
            {
                if(samplingProfile != null && samplingProfile.HalfLifeShares <= 0)
                    ctx.EstimatorSamples.Clear();

                // A no-op sweep is not a share. Preserve the next real share's
                // elapsed interval unless a new assignment starts a fresh window.
                ctx.LastShareTimestamp = ts;
                return newDiff;
            }
        }
        finally
        {
            Monitor.Exit(ctx);
        }

        return null;
    }

    public static void Pause(WorkerContextBase context)
    {
        var ctx = context?.VarDiff;
        if(ctx == null)
            return;

        lock(ctx)
        {
            if(ctx.IsRoutePaused)
                return;

            var ts = ctx.TimeProvider.GetTimestamp();
            if(ts < ctx.LastRetargetTimestamp || ctx.LastShareTimestamp is { } lastShare && ts < lastShare)
            {
                ctx.LastShareTimestamp = ts;
                ctx.LastRetargetTimestamp = ts;
                ctx.TimeBuffer = null;
                ctx.EstimatorSamples.Clear();
            }

            ctx.RoutePausedAtTimestamp = ts;
            ctx.RoutePausedActiveElapsedSeconds = ctx.LastShareTimestamp is { } previousShare
                ? ElapsedSeconds(ctx, previousShare, ts)
                : 0;
            ctx.RoutePausedShareCount = 0;
            ctx.RoutePausedShareDifficulty = context.Difficulty;
            ctx.IsRoutePaused = true;
        }
    }

    public static void Resume(WorkerContextBase context, VarDiffSamplingProfile samplingProfile = null)
    {
        var ctx = context?.VarDiff;
        if(ctx == null)
            return;

        lock(ctx)
        {
            if(!ctx.IsRoutePaused)
                return;

            var ts = ctx.TimeProvider.GetTimestamp();
            var pausedAt = ctx.RoutePausedAtTimestamp ?? ts;
            if(ts < pausedAt)
            {
                ctx.LastShareTimestamp = ts;
                ctx.LastRetargetTimestamp = ts;
                ctx.TimeBuffer = null;
                ctx.EstimatorSamples.Clear();
                ctx.RoutePausedShareCount = 0;
                ctx.IsRoutePaused = false;
                ctx.RoutePausedAtTimestamp = null;
                return;
            }

            PrepareEstimatorProfile(ctx, samplingProfile);
            var pausedDuration = ts - pausedAt;
            if(ctx.LastRetargetTimestamp <= long.MaxValue - pausedDuration)
                ctx.LastRetargetTimestamp += pausedDuration;
            else
                ctx.LastRetargetTimestamp = ts;

            if(ctx.RoutePausedShareCount > 0)
            {
                var interval = ctx.RoutePausedActiveElapsedSeconds / ctx.RoutePausedShareCount;
                if(double.IsFinite(interval) && interval > 0)
                {
                    var sampleCapacity = samplingProfile?.SampleCount ?? BufferSize;
                    var samplesToRetain = (int) Math.Min(ctx.RoutePausedShareCount, sampleCapacity);
                    if(samplingProfile == null)
                    {
                        ctx.TimeBuffer ??= new CircularBuffer<double>(BufferSize);
                        for(var i = 0; i < samplesToRetain; i++)
                            ctx.TimeBuffer.PushBack(interval);
                    }
                    else if(IsValid(samplingProfile))
                    {
                        for(var i = 0; i < samplesToRetain; i++)
                            ctx.EstimatorSamples.Add(new VarDiffSample(interval, ctx.RoutePausedShareDifficulty));
                        TrimEstimatorHistory(ctx);
                    }
                }

                // The accepted late shares account for the active interval ending
                // at pause. Start the next interval at resume.
                ctx.LastShareTimestamp = ts;
            }
            else if(ctx.LastShareTimestamp is { } lastShare)
            {
                if(lastShare <= long.MaxValue - pausedDuration)
                    ctx.LastShareTimestamp = lastShare + pausedDuration;
                else
                    ctx.LastShareTimestamp = ts;
            }
            else
            {
                // A route with no prior shares starts its first active interval
                // at resume; its paused lifetime is not hash time.
                ctx.LastShareTimestamp = ts;
            }

            ctx.RoutePausedShareCount = 0;
            ctx.RoutePausedActiveElapsedSeconds = 0;
            ctx.RoutePausedAtTimestamp = null;
            ctx.IsRoutePaused = false;
        }
    }

    private static void PrepareEstimatorProfile(VarDiffContext ctx, VarDiffSamplingProfile profile)
    {
        if(ctx.ActiveSamplingProfile != profile)
        {
            ctx.EstimatorSamples.Clear();
            if(profile == null)
                ctx.TimeBuffer = null;
            ctx.ActiveSamplingProfile = profile;
        }
    }

    private static bool IsValid(VarDiffSamplingProfile profile) =>
        profile.SampleCount is >= VarDiffSamplingProfile.MinimumSampleCount and <= MaximumEstimatorHistory &&
        double.IsFinite(profile.HalfLifeShares) && profile.HalfLifeShares >= 0 &&
        profile.HalfLifeShares <= VarDiffSamplingProfile.MaximumHalfLifeShares;

    private static void TrimEstimatorHistory(VarDiffContext ctx)
    {
        if(ctx.EstimatorSamples.Count > MaximumEstimatorHistory)
            ctx.EstimatorSamples.RemoveRange(0, ctx.EstimatorSamples.Count - MaximumEstimatorHistory);
    }

    private static (double AverageInterval, int SampleCount) CalculateAverageInterval(
        IReadOnlyList<VarDiffSample> history, double currentDifficulty, VarDiffSamplingProfile profile,
        VarDiffSample? additionalSample = null)
    {
        var availableCount = history.Count + (additionalSample.HasValue ? 1 : 0);
        var count = Math.Min(profile.SampleCount, availableCount);
        if(count <= 0)
            return (double.NaN, 0);

        var firstIndex = availableCount - count;
        var weightedDifficulty = 0d;
        var weightedElapsed = 0d;
        for(var index = firstIndex; index < availableCount; index++)
        {
            var sample = additionalSample.HasValue && index == history.Count
                ? additionalSample.Value
                : history[index];
            var age = availableCount - 1 - index;
            var weight = profile.HalfLifeShares <= 0
                ? 1d
                : Math.Pow(0.5, age / profile.HalfLifeShares);
            weightedDifficulty += weight * sample.Difficulty;
            weightedElapsed += weight * sample.ElapsedSeconds;
        }

        if(!double.IsFinite(weightedDifficulty) || weightedDifficulty <= 0 ||
           !double.IsFinite(weightedElapsed) || weightedElapsed < 0)
            return (double.NaN, count);

        // Convert mixed-difficulty history into the interval expected at the
        // worker's current difficulty. This keeps old observations valid after retargets.
        var averageInterval = currentDifficulty * weightedElapsed / weightedDifficulty;
        return (averageInterval, count);
    }

    private static double ElapsedSeconds(VarDiffContext ctx, long start, long end) =>
        ctx.TimeProvider.GetElapsedTime(start, end).TotalSeconds;

    private static bool RebaseInvalidTiming(VarDiffContext ctx, long ts, long previousTs)
    {
        if(ts >= previousTs && ts >= ctx.LastRetargetTimestamp &&
           ctx.TimeBuffer?.Any(x => !double.IsFinite(x) || x < 0) != true &&
           ctx.EstimatorSamples.All(x => double.IsFinite(x.ElapsedSeconds) && x.ElapsedSeconds >= 0 &&
               double.IsFinite(x.Difficulty) && x.Difficulty > 0))
            return false;

        ctx.LastShareTimestamp = ts;
        ctx.LastRetargetTimestamp = ts;
        ctx.TimeBuffer = null;
        ctx.EstimatorSamples.Clear();
        return true;
    }

    private static bool TryCalculateDifficulty(double difficulty, double targetTime, double average, int sampleCount,
        double maximum, double? retargetFraction, out double result, int sampleCapacity = BufferSize)
    {
        result = 0;
        if(!double.IsFinite(difficulty) || difficulty <= 0 ||
           !double.IsFinite(targetTime) || targetTime <= 0 ||
           !double.IsFinite(average) || average < 0 ||
           !double.IsFinite(maximum) || maximum <= 0)
            return false;

        var minimumAverage = MinimumWindow / Math.Min(sampleCount, sampleCapacity);
        if(average < minimumAverage)
        {
            if(targetTime <= minimumAverage)
            {
                result = Math.Min(difficulty, maximum);
                return true;
            }
            average = minimumAverage;
        }

        var product = difficulty * targetTime;
        var candidate = product / average;
        if(!double.IsFinite(candidate) || product == 0 || double.IsSubnormal(product))
        {
            var d = Math.ILogB(difficulty);
            var t = Math.ILogB(targetTime);
            var a = Math.ILogB(average);
            candidate = Math.ScaleB(Math.ScaleB(difficulty, -d) * Math.ScaleB(targetTime, -t) /
                Math.ScaleB(average, -a), d + t - a);
        }
        result = Math.Min(candidate, maximum);
        if(retargetFraction is double fraction && fraction < 1)
            result = Math.Exp(Math.Log(difficulty) + fraction * (Math.Log(result) - Math.Log(difficulty)));
        return double.IsFinite(result);
    }

    private static bool TryApplyNewDiff(ref double newDiff, double oldDiff, double minDiff, double maxDiff, long ts,
        VarDiffContext ctx, VarDiffConfig options, IMasterClock clock, bool requiresInteger)
    {
        if(requiresInteger)
        {
            var lower = minDiff;
            var upper = maxDiff;
            if(options.MaxDelta is double limit && (!double.IsFinite(limit) || limit < 0))
                return false;
            if(options.MaxDelta is > 0)
            {
                lower = Math.Max(lower, oldDiff - options.MaxDelta.Value);
                upper = Math.Min(upper, oldDiff + options.MaxDelta.Value);
            }
            if(options.MaxDeltaPercent is > 0)
            {
                var delta = oldDiff * (options.MaxDeltaPercent.Value / 100);
                lower = Math.Max(lower, oldDiff - delta);
                upper = Math.Min(upper, oldDiff + delta);
            }
            lower = Math.Ceiling(lower);
            upper = Math.Floor(upper);
            if(!double.IsFinite(lower) || !double.IsFinite(upper) || lower > upper)
                return false;
            newDiff = Math.Clamp(Math.Floor(newDiff), lower, upper);
            if(options.MaxDelta is > 0 && Math.Abs(newDiff - oldDiff) > options.MaxDelta.Value)
                return false;
        }
        else
        {
            if(options.MaxDelta is > 0)
            {
                var delta = Math.Abs(newDiff - oldDiff);
                if(delta > options.MaxDelta)
                    newDiff = newDiff > oldDiff
                        ? oldDiff + options.MaxDelta.Value
                        : oldDiff - options.MaxDelta.Value;
            }
            if(options.MaxDeltaPercent is > 0)
            {
                var delta = oldDiff * (options.MaxDeltaPercent.Value / 100);
                newDiff = Math.Clamp(newDiff, Math.Max(0, oldDiff - delta), Math.Min(maxDiff, oldDiff + delta));
            }
            if(newDiff < minDiff)
                newDiff = minDiff;
            if(newDiff > maxDiff)
                newDiff = maxDiff;
        }

        if(!(newDiff < oldDiff) && !(newDiff > oldDiff))
            return false;

        ctx.LastRetargetTimestamp = ts;
        ctx.LastUpdate = clock.Now;
        if(ctx.TimeBuffer != null)
            ctx.TimeBuffer = new CircularBuffer<double>(BufferSize);

        return true;
    }
}
