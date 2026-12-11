using System.Data;
using Miningcore.Mining;
using Miningcore.Persistence.Model;
using Miningcore.Persistence.Repositories;
using NLog;
using Contract = Miningcore.Contracts.Contract;

namespace Miningcore.Payments.PaymentSchemes;

/// <summary>
/// SOLO payout scheme implementation
/// </summary>
/// ReSharper disable once InconsistentNaming
public class SOLOPaymentScheme : IPayoutScheme
{
    public SOLOPaymentScheme(
        IShareRepository shareRepo,
        IBalanceRepository balanceRepo)
    {
        Contract.RequiresNonNull(shareRepo);
        Contract.RequiresNonNull(balanceRepo);

        this.shareRepo = shareRepo;
        this.balanceRepo = balanceRepo;
    }

    private readonly IBalanceRepository balanceRepo;
    private readonly IShareRepository shareRepo;
    private static readonly ILogger logger = LogManager.GetLogger("SOLO Payment");

    #region IPayoutScheme

    public async Task UpdateBalancesAsync(IDbConnection con, IDbTransaction tx, IMiningPool pool, IPayoutHandler payoutHandler,
        Block block, decimal blockReward, CancellationToken ct)
    {
        var poolConfig = pool.Config;

        // calculate rewards
        var rewards = new Dictionary<string, decimal>();
        var shareCutOffDate = CalculateRewards(block, blockReward, rewards, ct);

        // update balances
        foreach(var address in rewards.Keys)
        {
            var amount = rewards[address];

            if(amount > 0)
            {
                logger.Info(() => $"Crediting {address} with {payoutHandler.FormatAmount(amount)} for block {block.BlockHeight}");

                await balanceRepo.AddAmountAsync(con, tx, poolConfig.Id, address, amount, $"Reward for block {block.BlockHeight}");
            }
        }

        // delete discarded shares
        if(shareCutOffDate.HasValue)
        {
            var deleted = await shareRepo.DeleteSharesByMinerThroughAsync(con, tx, poolConfig.Id, block.Miner,
                shareCutOffDate.Value, ct);

            if(deleted > 0)
                logger.Info(() => $"Deleted {deleted} discarded shares for {block.Miner}");
        }
    }

    #endregion // IPayoutScheme

    private DateTime? CalculateRewards(Block block, decimal blockReward, Dictionary<string, decimal> rewards, CancellationToken ct)
    {
        rewards[block.Miner] = blockReward;

        return block.Created;
    }
}
