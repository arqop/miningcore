using Autofac;
using AutoMapper;
using Microsoft.IO;
using Miningcore.Blockchain.Bitcoin.Configuration;
using Miningcore.Configuration;
using Miningcore.Extensions;
using Miningcore.Messaging;
using Miningcore.Mining;
using Miningcore.Nicehash;
using Miningcore.Notifications.Messages;
using Miningcore.Persistence;
using Miningcore.Persistence.Repositories;
using Miningcore.Stratum;
using Miningcore.Time;
using Newtonsoft.Json;
using NBitcoin;

namespace Miningcore.Blockchain.Bitcoin.MergedMining;

[CoinFamily(CoinFamily.Bitcoin)]
public class MergedMiningBitcoinPool : BitcoinPool, IAuxiliaryMiningMetricsProvider
{
    public MergedMiningBitcoinPool(IComponentContext ctx,
        JsonSerializerSettings serializerSettings,
        IConnectionFactory cf,
        IStatsRepository statsRepo,
        IMapper mapper,
        IMasterClock clock,
        IMessageBus messageBus,
        RecyclableMemoryStreamManager rmsm,
        NicehashService nicehashService) :
        base(ctx, serializerSettings, cf, statsRepo, mapper, clock, messageBus, rmsm, nicehashService)
    {
    }

    private MergedMiningConfig mergedMiningConfig;
    private PoolConfig auxiliaryPoolConfig;
    private PoolConfig secondaryAuxiliaryPoolConfig;
    private PoolConfig tertiaryAuxiliaryPoolConfig;
    private PoolConfig quaternaryAuxiliaryPoolConfig;
    private PoolConfig quinaryAuxiliaryPoolConfig;
    private PoolConfig senaryAuxiliaryPoolConfig;

    private bool MergedMiningEnabled => mergedMiningConfig?.Enabled == true;

    public bool TryGetAuxiliaryMiningMetrics(string auxiliaryPoolId, out AuxiliaryMiningMetrics metrics)
    {
        if(manager is MergedMiningBitcoinJobManager mergedManager)
            return mergedManager.TryGetAuxiliaryMiningMetrics(auxiliaryPoolId, out metrics);

        metrics = null;
        return false;
    }

    protected override ValueTask<bool> CanIssueWorkAsync(CancellationToken ct) =>
        manager is MergedMiningBitcoinJobManager merged ? merged.MergedIntakeReadyAsync(ct) : base.CanIssueWorkAsync(ct);
    public override async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await base.RunAsync(ct);
        }
        finally
        {
            // StratumConnection stops awaiting request processing when a socket or host task
            // ends. Validated candidates are manager-owned, so keep the pool alive until their
            // daemon submission and durable database/recovery-journal paths have completed.
            if(manager is MergedMiningBitcoinJobManager mergedManager)
                await mergedManager.DrainCandidateOperationsAsync();
        }
    }

    public override void Configure(PoolConfig pc, ClusterConfig cc)
    {
        mergedMiningConfig = MergedMiningConfigLoader.GetNormalizedConfig(pc);
        auxiliaryPoolConfig = MergedMiningPayoutPolicy.Validate(pc, cc, requireAssignedTemplates: false);
        secondaryAuxiliaryPoolConfig = MergedMiningPayoutPolicy.ValidateSecondary(pc, cc);
        tertiaryAuxiliaryPoolConfig = MergedMiningPayoutPolicy.ValidateTertiary(pc, cc);
        quaternaryAuxiliaryPoolConfig = MergedMiningPayoutPolicy.ValidateQuaternary(pc, cc);
        quinaryAuxiliaryPoolConfig = MergedMiningPayoutPolicy.ValidateQuinary(pc, cc);
        senaryAuxiliaryPoolConfig = MergedMiningPayoutPolicy.ValidateSenary(pc, cc);
        base.Configure(pc, cc);
    }

    protected override WorkerContextBase CreateWorkerContext()
    {
        var context = new MergedMiningBitcoinWorkerContext();
        ConfigureWorkerDifficultyContext(context);
        return context;
    }

    protected override async Task<bool> ValidateWorkerAsync(BitcoinWorkerContext context,
        string minerName, string password, CancellationToken ct)
    {
        if(!MergedMiningEnabled)
            return await base.ValidateWorkerAsync(context, minerName, password, ct);

        if(manager is not MergedMiningBitcoinJobManager mergedManager)
            throw new InvalidOperationException("Merged-mining job manager is not configured");


        IDestination directDestination = null;

        // Validate the Bitcoin destination and snapshot it before making any
        // auxiliary RPC calls. Direct jobs retain that immutable address per job.
        if(mergedManager.DirectCoinbasePayoutEnabled)
        {
            directDestination = await mergedManager.ValidateDirectPayoutAddressAsync(
                minerName, ct);
            if(directDestination == null)
                return false;
        }
        else if(!await mergedManager.ValidateAddressAsync(minerName, ct))
            return false;

        var auxiliaryAddress = MergedMiningPasswordParser.GetValue(password,
            mergedMiningConfig.AddressParameter);
        var secondaryAuxiliaryAddress = secondaryAuxiliaryPoolConfig == null
            ? null
            : MergedMiningPasswordParser.GetValue(password,
                mergedMiningConfig.SecondaryAddressParameter);
        var tertiaryAuxiliaryAddress = tertiaryAuxiliaryPoolConfig == null
            ? null
            : MergedMiningPasswordParser.GetValue(password,
                mergedMiningConfig.TertiaryAddressParameter);
        var quinaryAuxiliaryAddress = quinaryAuxiliaryPoolConfig == null
            ? null
            : MergedMiningPasswordParser.GetValue(password,
                mergedMiningConfig.QuinaryAddressParameter);
        var senaryAuxiliaryAddress = senaryAuxiliaryPoolConfig == null
            ? null
            : MergedMiningPasswordParser.GetValue(password,
                mergedMiningConfig.SenaryAddressParameter);

        var quaternaryAuxiliaryAddress = quaternaryAuxiliaryPoolConfig == null
            ? null
            : MergedMiningPasswordParser.GetValue(password,
                mergedMiningConfig.QuaternaryAddressParameter);

        auxiliaryAddress = ResolveAuxiliaryAddress(auxiliaryAddress,
            auxiliaryPoolConfig, mergedMiningConfig.AddressParameter);

        if(string.IsNullOrWhiteSpace(auxiliaryAddress) &&
           mergedMiningConfig.RequireAuxAddress)
        {
            PublishAttributionRejection(MergedMiningAttributionRejection.Missing);
            return false;
        }

        if(!string.IsNullOrWhiteSpace(auxiliaryAddress))
        {
            var validation = await mergedManager.ValidateAuxiliaryAddressAsync(auxiliaryAddress, ct);

            if(validation == AuxiliaryAddressValidation.Invalid)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.Invalid);
                return false;
            }

            if(validation == AuxiliaryAddressValidation.Unavailable)
            {
                PublishAttributionRejection(
                    MergedMiningAttributionRejection.ValidationUnavailable);
                throw new StratumException(StratumError.Other,
                    "auxiliary payout-address validation is temporarily unavailable");
            }
        }

        if(context is not MergedMiningBitcoinWorkerContext mergedContext)
            throw new InvalidOperationException("Merged-mining worker context is not configured");

        mergedContext.AuxiliaryMiner = auxiliaryAddress;
        if(secondaryAuxiliaryPoolConfig != null)
        {
            secondaryAuxiliaryAddress = ResolveAuxiliaryAddress(secondaryAuxiliaryAddress, secondaryAuxiliaryPoolConfig,
                mergedMiningConfig.SecondaryAddressParameter);

            var secondaryValidation = await mergedManager.ValidateSecondaryAuxiliaryAddressAsync(
                secondaryAuxiliaryAddress, ct);
            if(secondaryValidation == AuxiliaryAddressValidation.Invalid)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.Invalid,
                    mergedMiningConfig.SecondaryAuxPoolId);
                return false;
            }
            if(secondaryValidation == AuxiliaryAddressValidation.Unavailable)
            {
                PublishAttributionRejection(
                    MergedMiningAttributionRejection.ValidationUnavailable,
                    mergedMiningConfig.SecondaryAuxPoolId);
                throw new StratumException(StratumError.Other,
                    "secondary auxiliary payout-address validation is temporarily unavailable");
            }
            mergedContext.SecondaryAuxiliaryMiner = secondaryAuxiliaryAddress;
        }
        if(tertiaryAuxiliaryPoolConfig != null)
        {
            tertiaryAuxiliaryAddress = ResolveAuxiliaryAddress(tertiaryAuxiliaryAddress, tertiaryAuxiliaryPoolConfig,
                mergedMiningConfig.TertiaryAddressParameter);
            var tertiaryValidation = await mergedManager.ValidateTertiaryAuxiliaryAddressAsync(
                tertiaryAuxiliaryAddress, ct);
            if(tertiaryValidation == AuxiliaryAddressValidation.Invalid)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.Invalid,
                    mergedMiningConfig.TertiaryAuxPoolId);
                return false;
            }
            if(tertiaryValidation == AuxiliaryAddressValidation.Unavailable)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.ValidationUnavailable,
                    mergedMiningConfig.TertiaryAuxPoolId);
                throw new StratumException(StratumError.Other,
                    "tertiary auxiliary payout-address validation is temporarily unavailable");
            }
            mergedContext.TertiaryAuxiliaryMiner = tertiaryAuxiliaryAddress;
        }
        if(quaternaryAuxiliaryPoolConfig != null)
        {
            quaternaryAuxiliaryAddress = ResolveAuxiliaryAddress(quaternaryAuxiliaryAddress, quaternaryAuxiliaryPoolConfig,
                mergedMiningConfig.QuaternaryAddressParameter);
            var validation = await mergedManager.ValidateQuaternaryAuxiliaryAddressAsync(quaternaryAuxiliaryAddress, ct);
            if(validation == AuxiliaryAddressValidation.Invalid)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.Invalid, mergedMiningConfig.QuaternaryAuxPoolId);
                return false;
            }
            if(validation == AuxiliaryAddressValidation.Unavailable)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.ValidationUnavailable, mergedMiningConfig.QuaternaryAuxPoolId);
                throw new StratumException(StratumError.Other, "quaternary auxiliary payout-address validation is temporarily unavailable");
            }
            mergedContext.QuaternaryAuxiliaryMiner = quaternaryAuxiliaryAddress;
        }

        if(quinaryAuxiliaryPoolConfig != null)
        {
            quinaryAuxiliaryAddress = ResolveAuxiliaryAddress(quinaryAuxiliaryAddress, quinaryAuxiliaryPoolConfig,
                mergedMiningConfig.QuinaryAddressParameter);
            var validation = await mergedManager.ValidateQuinaryAuxiliaryAddressAsync(quinaryAuxiliaryAddress, ct);
            if(validation == AuxiliaryAddressValidation.Invalid)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.Invalid, mergedMiningConfig.QuinaryAuxPoolId);
                return false;
            }
            if(validation == AuxiliaryAddressValidation.Unavailable)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.ValidationUnavailable, mergedMiningConfig.QuinaryAuxPoolId);
                throw new StratumException(StratumError.Other, "quinary auxiliary payout-address validation is temporarily unavailable");
            }
            mergedContext.QuinaryAuxiliaryMiner = quinaryAuxiliaryAddress;
        }

        if(senaryAuxiliaryPoolConfig != null)
        {
            senaryAuxiliaryAddress = ResolveAuxiliaryAddress(senaryAuxiliaryAddress, senaryAuxiliaryPoolConfig,
                mergedMiningConfig.SenaryAddressParameter);
            var validation = await mergedManager.ValidateSenaryAuxiliaryAddressAsync(senaryAuxiliaryAddress, ct);
            if(validation == AuxiliaryAddressValidation.Invalid)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.Invalid, mergedMiningConfig.SenaryAuxPoolId);
                return false;
            }
            if(validation == AuxiliaryAddressValidation.Unavailable)
            {
                PublishAttributionRejection(MergedMiningAttributionRejection.ValidationUnavailable, mergedMiningConfig.SenaryAuxPoolId);
                throw new StratumException(StratumError.Other, "senary auxiliary payout-address validation is temporarily unavailable");
            }
            mergedContext.SenaryAuxiliaryMiner = senaryAuxiliaryAddress;
        }

        if(directDestination != null)
            await context.SetDirectPayoutAuthorizationAsync(minerName,
                directDestination, ct);

        return true;
    }

    private string ResolveAuxiliaryAddress(string suppliedAddress,
        PoolConfig auxiliaryPool, string addressParameter)
    {
        if(!string.IsNullOrWhiteSpace(suppliedAddress))
            return suppliedAddress;

        logger.Info(() =>
            $"[{poolConfig.Id}] No {addressParameter} payout address supplied; using configured pool address for {auxiliaryPool.Id}");
        return auxiliaryPool?.Address;
    }

    private void PublishAttributionRejection(
        MergedMiningAttributionRejection reason, string auxPoolId = null) =>
        messageBus.SendMessage(new MergedMiningAttributionRejectedTelemetryEvent(
            poolConfig.Id, auxPoolId ?? mergedMiningConfig.AuxPoolId, reason));
}
