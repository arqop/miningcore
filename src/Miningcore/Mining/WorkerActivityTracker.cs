using System.Security.Cryptography;
using System.Text;
using Miningcore.Configuration;

namespace Miningcore.Mining;

public sealed record WorkerActivitySnapshot(string PoolId, string ConnectionId, int Port,
    string IdentityKey, string IdentityScope, string Miner, string Worker, string UserAgent,
    double Difficulty, double? PreviousDifficulty, DateTime LastActivity, DateTime ConnectedAt,
    DateTime? DisconnectedAt, bool Ambiguous);

public interface IWorkerActivityTracker
{
    void Update(string poolId, string connectionId, int port, WorkerContextBase context);
    void Disconnect(string connectionId);
    bool TryGetReconnectDifficulty(string poolId, string miner, string worker, out double difficulty);
    IReadOnlyList<WorkerActivitySnapshot> GetPool(string poolId);
}

public sealed class WorkerActivityTracker : IWorkerActivityTracker
{
    private const int MaximumEntries = 20_000;
    private readonly object sync = new();
    private readonly Dictionary<string, WorkerActivitySnapshot> sessions = new(StringComparer.Ordinal);
    private readonly byte[] secret = RandomNumberGenerator.GetBytes(32);
    private readonly ClusterConfig config;

    public WorkerActivityTracker(ClusterConfig config = null) => this.config = config ?? new ClusterConfig();

    public void Update(string poolId, string connectionId, int port, WorkerContextBase context)
    {
        if(!context.IsAuthorized || string.IsNullOrWhiteSpace(context.Miner)) return;
        var worker = context.Worker ?? string.Empty;
        var scope = string.IsNullOrEmpty(worker) ? "account" : "worker";
        var key = IdentityKey(poolId, context.Miner, worker);
        lock(sync)
        {
            Prune(DateTime.UtcNow);
            if(!sessions.TryGetValue(connectionId, out var existing) && sessions.Count >= MaximumEntries) return;
            var connectedAt = existing?.ConnectedAt ?? DateTime.UtcNow;
            var same = sessions.Values.Where(x => x.IdentityKey == key && x.ConnectionId != connectionId &&
                x.DisconnectedAt == null).ToArray();
            sessions[connectionId] = new(poolId, connectionId, port, key, scope, context.Miner, worker,
                context.UserAgent, context.Difficulty, context.PreviousDifficulty, context.LastActivity,
                connectedAt, null, same.Length > 0 || (string.IsNullOrEmpty(worker) && same.Length > 0));
            if(same.Length > 0)
                foreach(var match in same) sessions[match.ConnectionId] = match with { Ambiguous = true };
        }
    }

    public bool TryGetReconnectDifficulty(string poolId, string miner, string worker, out double difficulty)
    {
        difficulty = default;
        if(string.IsNullOrWhiteSpace(miner)) return false;
        var key = IdentityKey(poolId, miner, worker ?? string.Empty);
        lock(sync)
        {
            var now = DateTime.UtcNow;
            Prune(now);
            if(string.IsNullOrEmpty(worker)) return false;
            var match = sessions.Values.Where(x => x.IdentityKey == key && x.DisconnectedAt != null &&
                x.IdentityScope == "worker" && !x.Ambiguous &&
                now - x.DisconnectedAt <= TimeSpan.FromSeconds(config.MinerActivityCacheDurationSeconds))
                .OrderByDescending(x => x.DisconnectedAt).FirstOrDefault();
            if(match == null || !double.IsFinite(match.Difficulty) || match.Difficulty <= 0)
                return false;
            difficulty = match.Difficulty;
            return true;
        }
    }

    private string IdentityKey(string poolId, string miner, string worker)
    {
        var keyData = Encoding.UTF8.GetBytes($"v1:{poolId.Length}:{poolId}{miner.Length}:{miner}{worker.Length}:{worker}");
        return "v1_" + Convert.ToHexString(HMACSHA256.HashData(secret, keyData)).ToLowerInvariant();
    }

    public void Disconnect(string connectionId)
    {
        lock(sync)
            if(sessions.TryGetValue(connectionId, out var snapshot))
                sessions[connectionId] = snapshot with { DisconnectedAt = DateTime.UtcNow };
    }

    public IReadOnlyList<WorkerActivitySnapshot> GetPool(string poolId)
    {
        lock(sync)
        {
            Prune(DateTime.UtcNow);
            return sessions.Values.Where(x => x.PoolId == poolId).OrderByDescending(x => x.LastActivity).ToArray();
        }
    }

    private void Prune(DateTime now)
    {
        var retention = TimeSpan.FromSeconds(config.MinerActivityCacheDurationSeconds);
        foreach(var id in sessions.Where(x => x.Value.DisconnectedAt is { } ended && now - ended >= retention)
            .Select(x => x.Key).ToArray()) sessions.Remove(id);
    }
}
