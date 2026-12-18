using Miningcore.Blockchain;
using Miningcore.Configuration;

namespace Miningcore.Mining;

public sealed record AuxiliaryMiningMetrics(
    string ParentPoolId,
    uint Height,
    int ChainId,
    double Difficulty);

public interface IAuxiliaryMiningMetricsProvider
{
    bool TryGetAuxiliaryMiningMetrics(string auxiliaryPoolId, out AuxiliaryMiningMetrics metrics);
}

public interface IMiningPool
{
    PoolConfig Config { get; }
    PoolStats PoolStats { get; }
    BlockchainStats NetworkStats { get; }
    double ShareMultiplier { get; }
    void Configure(PoolConfig pc, ClusterConfig cc);
    double HashrateFromShares(double shares, double interval);
    Task RunAsync(CancellationToken ct);
}
