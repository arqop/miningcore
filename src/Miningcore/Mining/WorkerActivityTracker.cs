using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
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

public sealed class WorkerActivityTracker : IWorkerActivityTracker, IDisposable
{
    private const int MaximumEntries = 20_000;
    private const int PersistenceVersion = 1;
    private static readonly TimeSpan PersistenceInterval = TimeSpan.FromSeconds(15);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly object sync = new();
    private readonly object persistenceSync = new();
    private readonly Dictionary<string, WorkerActivitySnapshot> sessions = new(StringComparer.Ordinal);
    private readonly ClusterConfig config;
    private readonly ILogger<WorkerActivityTracker> logger;
    private readonly string persistencePath;
    private readonly Timer persistenceTimer;
    private byte[] secret = RandomNumberGenerator.GetBytes(32);
    private bool persistenceDirty;
    private bool disposed;

    public WorkerActivityTracker(ClusterConfig config = null, ILogger<WorkerActivityTracker> logger = null)
    {
        this.config = config ?? new ClusterConfig();
        this.logger = logger;
        persistencePath = string.IsNullOrWhiteSpace(this.config.MinerActivityCacheFile)
            ? null
            : Path.GetFullPath(this.config.MinerActivityCacheFile);

        if(persistencePath == null)
            return;

        LoadPersistedState();
        persistenceTimer = new Timer(_ => Persist(), null, PersistenceInterval, PersistenceInterval);
    }

    public void Update(string poolId, string connectionId, int port, WorkerContextBase context)
    {
        if(!context.IsAuthorized || string.IsNullOrWhiteSpace(context.Miner)) return;
        var worker = context.Worker ?? string.Empty;
        var scope = string.IsNullOrEmpty(worker) ? "account" : "worker";
        var key = IdentityKey(poolId, context.Miner, worker);
        lock(sync)
        {
            if(Prune(DateTime.UtcNow))
                persistenceDirty = true;
            if(!sessions.TryGetValue(connectionId, out var existing) && sessions.Count >= MaximumEntries) return;
            var connectedAt = existing?.ConnectedAt ?? DateTime.UtcNow;
            var same = sessions.Values.Where(x => x.IdentityKey == key && x.ConnectionId != connectionId &&
                x.DisconnectedAt == null).ToArray();
            sessions[connectionId] = new(poolId, connectionId, port, key, scope, context.Miner, worker,
                context.UserAgent, context.Difficulty, context.PreviousDifficulty, context.LastActivity,
                connectedAt, null, same.Length > 0);
            if(same.Length > 0)
                foreach(var match in same) sessions[match.ConnectionId] = match with { Ambiguous = true };
            persistenceDirty = true;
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
            if(Prune(now))
                persistenceDirty = true;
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
        {
            if(sessions.TryGetValue(connectionId, out var snapshot))
            {
                sessions[connectionId] = snapshot with { DisconnectedAt = DateTime.UtcNow };
                persistenceDirty = true;
            }
        }
    }

    public IReadOnlyList<WorkerActivitySnapshot> GetPool(string poolId)
    {
        lock(sync)
        {
            if(Prune(DateTime.UtcNow))
                persistenceDirty = true;
            return sessions.Values.Where(x => x.PoolId == poolId).OrderByDescending(x => x.LastActivity).ToArray();
        }
    }

    private bool Prune(DateTime now)
    {
        var retention = TimeSpan.FromSeconds(config.MinerActivityCacheDurationSeconds);
        var expired = sessions.Where(x => x.Value.DisconnectedAt is { } ended && now - ended >= retention)
            .Select(x => x.Key).ToArray();
        foreach(var id in expired)
            sessions.Remove(id);
        return expired.Length > 0;
    }

    private void LoadPersistedState()
    {
        if(!File.Exists(persistencePath))
            return;

        try
        {
            var info = new FileInfo(persistencePath);
            if(info.Length is <= 0 or > 16 * 1024 * 1024)
                throw new InvalidDataException("Worker activity cache file has an invalid size");

            var state = JsonSerializer.Deserialize<PersistedState>(File.ReadAllBytes(persistencePath), JsonOptions);
            if(state is null || state.Sessions is null || state.Version != PersistenceVersion ||
               !TryDecodeSecret(state.Secret, out var persistedSecret))
                throw new InvalidDataException("Worker activity cache file has an unsupported or invalid format");

            secret = persistedSecret;
            var now = DateTime.UtcNow;
            var savedAt = state.SavedAtUtc.Kind == DateTimeKind.Utc
                ? state.SavedAtUtc
                : state.SavedAtUtc.ToUniversalTime();
            var retention = TimeSpan.FromSeconds(config.MinerActivityCacheDurationSeconds);

            foreach(var persisted in state.Sessions.Take(MaximumEntries))
            {
                if(persisted is null || string.IsNullOrWhiteSpace(persisted.PoolId) ||
                   string.IsNullOrWhiteSpace(persisted.ConnectionId) ||
                   string.IsNullOrWhiteSpace(persisted.IdentityKey) ||
                   !double.IsFinite(persisted.Difficulty) || persisted.Difficulty <= 0)
                    continue;

                // The disk cache stores only the HMAC identity key. Raw miner,
                // worker and user-agent strings are intentionally not persisted.
                // A process restart turns active sessions into disconnected entries
                // at the last checkpoint.
                var disconnectedAt = persisted.DisconnectedAt ?? savedAt;
                if(now - disconnectedAt >= retention)
                    continue;
                sessions[persisted.ConnectionId] = new WorkerActivitySnapshot(
                    persisted.PoolId, persisted.ConnectionId, persisted.Port, persisted.IdentityKey,
                    persisted.IdentityScope, string.Empty, string.Empty, string.Empty, persisted.Difficulty,
                    persisted.PreviousDifficulty, persisted.LastActivity, persisted.ConnectedAt,
                    disconnectedAt, persisted.Ambiguous);
            }

            logger?.LogInformation("Loaded {Count} worker activity cache entries from persistent state", sessions.Count);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or FormatException)
        {
            secret = RandomNumberGenerator.GetBytes(32);
            sessions.Clear();
            persistenceDirty = true;
            logger?.LogWarning(ex, "Could not load the persisted worker activity cache; starting with an empty cache");
        }
    }

    private static bool TryDecodeSecret(string value, out byte[] decoded)
    {
        decoded = null;
        if(string.IsNullOrWhiteSpace(value))
            return false;
        try
        {
            decoded = Convert.FromBase64String(value);
            return decoded.Length == 32;
        }
        catch(FormatException)
        {
            return false;
        }
    }

    private void Persist()
    {
        if(persistencePath == null)
            return;

        lock(persistenceSync)
        {
            PersistedState state;
            lock(sync)
            {
                if(disposed || !persistenceDirty)
                    return;
                state = new PersistedState
                {
                    Version = PersistenceVersion,
                    Secret = Convert.ToBase64String(secret),
                    SavedAtUtc = DateTime.UtcNow,
                    Sessions = sessions.Values.Select(ToPersistedSession).ToArray()
                };
                persistenceDirty = false;
            }

            try
            {
                WritePersistedState(state);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException)
            {
                lock(sync)
                    persistenceDirty = true;
                logger?.LogWarning(ex, "Could not persist the worker activity cache");
            }
        }
    }

    private static PersistedSession ToPersistedSession(WorkerActivitySnapshot snapshot) => new()
    {
        PoolId = snapshot.PoolId,
        ConnectionId = snapshot.ConnectionId,
        Port = snapshot.Port,
        IdentityKey = snapshot.IdentityKey,
        IdentityScope = snapshot.IdentityScope,
        Difficulty = snapshot.Difficulty,
        PreviousDifficulty = snapshot.PreviousDifficulty,
        LastActivity = snapshot.LastActivity,
        ConnectedAt = snapshot.ConnectedAt,
        DisconnectedAt = snapshot.DisconnectedAt,
        Ambiguous = snapshot.Ambiguous
    };

    private void WritePersistedState(PersistedState state)
    {
        var directory = Path.GetDirectoryName(persistencePath);
        if(!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temporaryPath = persistencePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = FileOptions.WriteThrough
            };
            if(OperatingSystem.IsLinux())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

            using(var stream = new FileStream(temporaryPath, options))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }

            File.Move(temporaryPath, persistencePath, true);
        }
        finally
        {
            if(File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    public void Dispose()
    {
        if(persistencePath == null)
            return;

        persistenceTimer?.Dispose();
        lock(sync)
        {
            if(disposed)
                return;
            var now = DateTime.UtcNow;
            foreach(var entry in sessions.Where(x => x.Value.DisconnectedAt == null).ToArray())
                sessions[entry.Key] = entry.Value with { DisconnectedAt = now };
            persistenceDirty = true;
        }

        PersistOnDispose();
    }

    private void PersistOnDispose()
    {
        lock(persistenceSync)
        {
            PersistedState state;
            lock(sync)
            {
                if(disposed)
                    return;
                state = new PersistedState
                {
                    Version = PersistenceVersion,
                    Secret = Convert.ToBase64String(secret),
                    SavedAtUtc = DateTime.UtcNow,
                    Sessions = sessions.Values.Select(ToPersistedSession).ToArray()
                };
                disposed = true;
                persistenceDirty = false;
            }

            try
            {
                WritePersistedState(state);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException)
            {
                logger?.LogWarning(ex, "Could not persist the worker activity cache during shutdown");
            }
        }
    }

    private sealed class PersistedState
    {
        public int Version { get; set; }
        public string Secret { get; set; }
        public DateTime SavedAtUtc { get; set; }
        public PersistedSession[] Sessions { get; set; } = Array.Empty<PersistedSession>();
    }

    private sealed class PersistedSession
    {
        public string PoolId { get; set; }
        public string ConnectionId { get; set; }
        public int Port { get; set; }
        public string IdentityKey { get; set; }
        public string IdentityScope { get; set; }
        public double Difficulty { get; set; }
        public double? PreviousDifficulty { get; set; }
        public DateTime LastActivity { get; set; }
        public DateTime ConnectedAt { get; set; }
        public DateTime? DisconnectedAt { get; set; }
        public bool Ambiguous { get; set; }
    }
}
