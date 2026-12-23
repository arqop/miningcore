using Miningcore.Blockchain.Bitcoin.Configuration;
using Miningcore.Configuration;
using Miningcore.Mining;

namespace Miningcore.Blockchain.Bitcoin.MergedMining;

/// <summary>One configuration contract for deployment preflight and job-manager startup.</summary>
internal static class MergedMiningPayoutPolicy
{
    internal static PoolConfig ValidateSecondary(PoolConfig parent, ClusterConfig cluster)
    {
        var merged = MergedMiningConfigLoader.GetNormalizedConfig(parent);
        if(merged?.Enabled != true || string.IsNullOrWhiteSpace(merged.SecondaryAuxPoolId))
            return null;
        if(merged.AuxiliaryChainId == merged.SecondaryAuxiliaryChainId)
            throw new PoolStartupException("Merged-mining auxiliary children must use different chain IDs", parent.Id);

        var auxiliary = cluster.Pools.FirstOrDefault(pool =>
            string.Equals(pool.Id, merged.SecondaryAuxPoolId, StringComparison.OrdinalIgnoreCase));
        if(auxiliary == null || !auxiliary.Enabled || !auxiliary.AuxiliaryOnly ||
           auxiliary.EnableInternalStratum == true)
            throw new PoolStartupException($"Merged-mining secondary auxiliary pool '{merged.SecondaryAuxPoolId}' must exist, be enabled, and have no standalone Stratum listener", parent.Id);
        EnsurePaymentProcessing(auxiliary, "secondary auxiliary");
        if(auxiliary.Template is not BitcoinTemplate coin ||
           !string.Equals(coin.Symbol, merged.SecondaryAuxiliarySymbol, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException($"Merged-mining secondary auxiliary pool '{auxiliary.Id}' must use {merged.SecondaryAuxiliarySymbol}", parent.Id);
        if(string.IsNullOrWhiteSpace(auxiliary.Address) || auxiliary.Daemons == null || auxiliary.Daemons.Length == 0)
            throw new PoolStartupException($"Merged-mining secondary auxiliary pool '{auxiliary.Id}' requires a pool address and daemon", parent.Id);
        if(!MergedMiningPasswordParser.IsValidAddressParameter(merged.SecondaryAddressParameter) ||
           merged.SecondaryAddressParameter.Equals(merged.AddressParameter, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException("mergedMining.secondaryAddressParameter is invalid or duplicates another payout parameter", parent.Id);
        return auxiliary;
    }

    internal static PoolConfig ValidateTertiary(PoolConfig parent, ClusterConfig cluster)
    {
        var merged = MergedMiningConfigLoader.GetNormalizedConfig(parent);
        if(merged?.Enabled != true || string.IsNullOrWhiteSpace(merged.TertiaryAuxPoolId))
            return null;
        if(!merged.LegacyGetAuxBlock)
            throw new PoolStartupException("Tertiary AuxPoW children currently require the legacy getauxblock RPC mode", parent.Id);
        if(merged.TertiaryAuxiliaryChainId == merged.AuxiliaryChainId ||
           merged.TertiaryAuxiliaryChainId == merged.SecondaryAuxiliaryChainId)
            throw new PoolStartupException("Merged-mining auxiliary children must use different chain IDs", parent.Id);
        var auxiliary = cluster.Pools.FirstOrDefault(pool =>
            string.Equals(pool.Id, merged.TertiaryAuxPoolId, StringComparison.OrdinalIgnoreCase));
        if(auxiliary == null || !auxiliary.Enabled || !auxiliary.AuxiliaryOnly ||
           auxiliary.EnableInternalStratum == true)
            throw new PoolStartupException($"Merged-mining tertiary auxiliary pool '{merged.TertiaryAuxPoolId}' must exist, be enabled, and have no standalone Stratum listener", parent.Id);
        EnsurePaymentProcessing(auxiliary, "tertiary auxiliary");
        if(auxiliary.Template is not BitcoinTemplate coin ||
           !string.Equals(coin.Symbol, merged.TertiaryAuxiliarySymbol, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException($"Merged-mining tertiary auxiliary pool '{auxiliary.Id}' must use {merged.TertiaryAuxiliarySymbol}", parent.Id);
        if(string.IsNullOrWhiteSpace(auxiliary.Address) || auxiliary.Daemons == null || auxiliary.Daemons.Length == 0)
            throw new PoolStartupException($"Merged-mining tertiary auxiliary pool '{auxiliary.Id}' requires a pool address and daemon", parent.Id);
        if(!MergedMiningPasswordParser.IsValidAddressParameter(merged.TertiaryAddressParameter) ||
           merged.TertiaryAddressParameter.Equals(merged.AddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.TertiaryAddressParameter.Equals(merged.SecondaryAddressParameter, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException("mergedMining.tertiaryAddressParameter is invalid or duplicates another payout parameter", parent.Id);
        return auxiliary;
    }

    internal static PoolConfig ValidateQuaternary(PoolConfig parent, ClusterConfig cluster)
    {
        var merged = MergedMiningConfigLoader.GetNormalizedConfig(parent);
        if(merged?.Enabled != true || string.IsNullOrWhiteSpace(merged.QuaternaryAuxPoolId))
            return null;
        if(new[] { merged.AuxiliaryChainId, merged.SecondaryAuxiliaryChainId, merged.TertiaryAuxiliaryChainId, merged.QuaternaryAuxiliaryChainId }.Distinct().Count() != 4)
            throw new PoolStartupException("Merged-mining auxiliary children must use different chain IDs", parent.Id);
        var auxiliary = cluster.Pools.FirstOrDefault(pool =>
            string.Equals(pool.Id, merged.QuaternaryAuxPoolId, StringComparison.OrdinalIgnoreCase));
        if(auxiliary == null || !auxiliary.Enabled || !auxiliary.AuxiliaryOnly ||
           auxiliary.EnableInternalStratum == true)
            throw new PoolStartupException($"Merged-mining quaternary auxiliary pool '{merged.QuaternaryAuxPoolId}' must exist, be enabled, and have no standalone Stratum listener", parent.Id);
        EnsurePaymentProcessing(auxiliary, "quaternary auxiliary");
        if(auxiliary.Template is not BitcoinTemplate coin ||
           !string.Equals(coin.Symbol, merged.QuaternaryAuxiliarySymbol, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException($"Merged-mining quaternary auxiliary pool '{auxiliary.Id}' must use {merged.QuaternaryAuxiliarySymbol}", parent.Id);
        if(string.IsNullOrWhiteSpace(auxiliary.Address) || auxiliary.Daemons == null || auxiliary.Daemons.Length == 0)
            throw new PoolStartupException($"Merged-mining quaternary auxiliary pool '{auxiliary.Id}' requires a pool address and daemon", parent.Id);
        if(!MergedMiningPasswordParser.IsValidAddressParameter(merged.QuaternaryAddressParameter) ||
           merged.QuaternaryAddressParameter.Equals(merged.AddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.QuaternaryAddressParameter.Equals(merged.SecondaryAddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.QuaternaryAddressParameter.Equals(merged.TertiaryAddressParameter, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException("mergedMining.quaternaryAddressParameter is invalid or duplicates another payout parameter", parent.Id);
        return auxiliary;
    }

    internal static PoolConfig ValidateQuinary(PoolConfig parent, ClusterConfig cluster)
    {
        var merged = MergedMiningConfigLoader.GetNormalizedConfig(parent);
        if(merged?.Enabled != true || string.IsNullOrWhiteSpace(merged.QuinaryAuxPoolId))
            return null;
        if(string.IsNullOrWhiteSpace(merged.AuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.SecondaryAuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.TertiaryAuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.QuaternaryAuxPoolId))
            throw new PoolStartupException("The fifth merged-mining child requires all four preceding children", parent.Id);
        if(new[] { merged.AuxiliaryChainId, merged.SecondaryAuxiliaryChainId, merged.TertiaryAuxiliaryChainId, merged.QuaternaryAuxiliaryChainId, merged.QuinaryAuxiliaryChainId }.Distinct().Count() != 5)
            throw new PoolStartupException("Merged-mining auxiliary children must use different chain IDs", parent.Id);
        var auxiliary = cluster.Pools.FirstOrDefault(pool =>
            string.Equals(pool.Id, merged.QuinaryAuxPoolId, StringComparison.OrdinalIgnoreCase));
        if(auxiliary == null || !auxiliary.Enabled || !auxiliary.AuxiliaryOnly ||
           auxiliary.EnableInternalStratum == true)
            throw new PoolStartupException($"Merged-mining quinary auxiliary pool '{merged.QuinaryAuxPoolId}' must exist, be enabled, and have no standalone Stratum listener", parent.Id);
        EnsurePaymentProcessing(auxiliary, "quinary auxiliary");
        if(auxiliary.Template is not BitcoinTemplate coin ||
           !string.Equals(coin.Symbol, merged.QuinaryAuxiliarySymbol, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException($"Merged-mining quinary auxiliary pool '{auxiliary.Id}' must use {merged.QuinaryAuxiliarySymbol}", parent.Id);
        if(string.IsNullOrWhiteSpace(auxiliary.Address) || auxiliary.Daemons == null || auxiliary.Daemons.Length == 0)
            throw new PoolStartupException($"Merged-mining quinary auxiliary pool '{auxiliary.Id}' requires a pool address and daemon", parent.Id);
        if(!MergedMiningPasswordParser.IsValidAddressParameter(merged.QuinaryAddressParameter) ||
           merged.QuinaryAddressParameter.Equals(merged.AddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.QuinaryAddressParameter.Equals(merged.SecondaryAddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.QuinaryAddressParameter.Equals(merged.TertiaryAddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.QuinaryAddressParameter.Equals(merged.QuaternaryAddressParameter, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException("mergedMining.quinaryAddressParameter is invalid or duplicates another payout parameter", parent.Id);
        return auxiliary;
    }

    internal static PoolConfig ValidateSenary(PoolConfig parent, ClusterConfig cluster)
    {
        var merged = MergedMiningConfigLoader.GetNormalizedConfig(parent);
        if(merged?.Enabled != true || string.IsNullOrWhiteSpace(merged.SenaryAuxPoolId))
            return null;
        if(string.IsNullOrWhiteSpace(merged.AuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.SecondaryAuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.TertiaryAuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.QuaternaryAuxPoolId) ||
           string.IsNullOrWhiteSpace(merged.QuinaryAuxPoolId))
            throw new PoolStartupException("The sixth merged-mining child requires all five preceding children", parent.Id);
        if(new[] { merged.AuxiliaryChainId, merged.SecondaryAuxiliaryChainId, merged.TertiaryAuxiliaryChainId, merged.QuaternaryAuxiliaryChainId, merged.QuinaryAuxiliaryChainId, merged.SenaryAuxiliaryChainId }.Distinct().Count() != 6)
            throw new PoolStartupException("Merged-mining auxiliary children must use different chain IDs", parent.Id);
        var auxiliary = cluster.Pools.FirstOrDefault(pool =>
            string.Equals(pool.Id, merged.SenaryAuxPoolId, StringComparison.OrdinalIgnoreCase));
        if(auxiliary == null || !auxiliary.Enabled || !auxiliary.AuxiliaryOnly ||
           auxiliary.EnableInternalStratum == true)
            throw new PoolStartupException($"Merged-mining senary auxiliary pool '{merged.SenaryAuxPoolId}' must exist, be enabled, and have no standalone Stratum listener", parent.Id);
        EnsurePaymentProcessing(auxiliary, "senary auxiliary");
        if(auxiliary.Template is not BitcoinTemplate coin ||
           !string.Equals(coin.Symbol, merged.SenaryAuxiliarySymbol, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException($"Merged-mining senary auxiliary pool '{auxiliary.Id}' must use {merged.SenaryAuxiliarySymbol}", parent.Id);
        if(string.IsNullOrWhiteSpace(auxiliary.Address) || auxiliary.Daemons == null || auxiliary.Daemons.Length == 0)
            throw new PoolStartupException($"Merged-mining senary auxiliary pool '{auxiliary.Id}' requires a pool address and daemon", parent.Id);
        if(!MergedMiningPasswordParser.IsValidAddressParameter(merged.SenaryAddressParameter) ||
           merged.SenaryAddressParameter.Equals(merged.AddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.SenaryAddressParameter.Equals(merged.SecondaryAddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.SenaryAddressParameter.Equals(merged.TertiaryAddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.SenaryAddressParameter.Equals(merged.QuaternaryAddressParameter, StringComparison.OrdinalIgnoreCase) ||
           merged.SenaryAddressParameter.Equals(merged.QuinaryAddressParameter, StringComparison.OrdinalIgnoreCase))
            throw new PoolStartupException("mergedMining.senaryAddressParameter is invalid or duplicates another payout parameter", parent.Id);
        return auxiliary;
    }

    internal static PoolConfig Validate(PoolConfig parent, ClusterConfig cluster,
        bool requireAssignedTemplates)
    {
        var merged = MergedMiningConfigLoader.GetNormalizedConfig(parent);
        if(merged?.Enabled != true)
            return null;

        EnsurePaymentProcessing(parent, "parent");
        if(merged.RouteRevision<1)
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': mergedMining.routeRevision must be positive",parent.Id);
        if(string.IsNullOrWhiteSpace(merged.AuxPoolId))
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': mergedMining.auxPoolId is required", parent.Id);

        var auxiliary = cluster.Pools.FirstOrDefault(pool =>
            string.Equals(pool.Id, merged.AuxPoolId, StringComparison.OrdinalIgnoreCase));
        if(auxiliary == null)
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': Configured mergedMining.auxPoolId was not found; check the auxiliary pool id", parent.Id);
        if(string.Equals(auxiliary.Id, parent.Id, StringComparison.OrdinalIgnoreCase))
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': Parent and auxiliary pool ids must be different", parent.Id);
        if(!auxiliary.Enabled)
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': Auxiliary pool '{auxiliary.Id}' must be enabled", parent.Id);

        EnsurePaymentProcessing(auxiliary, "auxiliary");
        if(requireAssignedTemplates && parent.Template == null)
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': coin template was not assigned", parent.Id);
        if(requireAssignedTemplates && auxiliary.Template == null)
            throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': Auxiliary pool '{auxiliary.Id}' coin template was not assigned", parent.Id);
        var legacyAux = merged.LegacyGetAuxBlock;
        if(requireAssignedTemplates || parent.Template != null)
        {
            if(parent.Template is not BitcoinTemplate parentCoin ||
               legacyAux && !string.Equals(parentCoin.Symbol, "BTC", StringComparison.OrdinalIgnoreCase))
                throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': parent must use the Bitcoin coin family{(legacyAux ? " and BTC for legacy getauxblock mode" : string.Empty)}", parent.Id);
        }
        if(requireAssignedTemplates || auxiliary.Template != null)
        {
            if(auxiliary.Template is not BitcoinTemplate auxiliaryCoin)
                throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': Auxiliary pool '{auxiliary.Id}' must use the Bitcoin coin family", parent.Id);
            var expectedSymbol = merged.AuxiliarySymbol;
            if(!string.Equals(auxiliaryCoin.Symbol, expectedSymbol, StringComparison.OrdinalIgnoreCase))
                throw new TrustedPoolStartupException($"Merged-mining parent pool '{parent.Id}': Auxiliary pool '{auxiliary.Id}' must use {expectedSymbol} for this AuxPoW mode", parent.Id);
        }

        if(legacyAux && (!auxiliary.AuxiliaryOnly || auxiliary.EnableInternalStratum == true))
            throw new PoolStartupException($"Merged-mining auxiliary pool '{auxiliary.Id}' must set auxiliaryOnly=true and disable its standalone Stratum listener because this chain's getauxblock RPC does not provide standalone getblocktemplate work", auxiliary.Id);

        if(string.IsNullOrWhiteSpace(auxiliary.Address))
            throw new PoolStartupException($"Merged-mining parent pool '{parent.Id}': Auxiliary pool '{auxiliary.Id}' requires a pool wallet address", parent.Id);
        if(auxiliary.Daemons == null || auxiliary.Daemons.Length == 0)
            throw new PoolStartupException($"Merged-mining parent pool '{parent.Id}': Auxiliary pool '{auxiliary.Id}' requires a daemon endpoint", parent.Id);
        if(!MergedMiningPasswordParser.IsValidAddressParameter(merged.AddressParameter))
            throw new PoolStartupException($"Merged-mining parent pool '{parent.Id}': mergedMining.addressParameter must not be 'd' or contain ';' or '='", parent.Id);
        return auxiliary;
    }

    private static void EnsurePaymentProcessing(PoolConfig pool, string role)
    {
        if(pool.PaymentProcessing?.Enabled != true)
            throw new PoolStartupException(
                $"Merged-mining {role} pool '{pool.Id}' requires enabled payment processing for accounting; to pause payouts, keep both pool switches enabled and set cluster paymentProcessing.paused=true",
                pool.Id);
        if(pool.PaymentProcessing.PayoutScheme is not (PayoutScheme.SOLO or
               PayoutScheme.PPS or PayoutScheme.PROP or PayoutScheme.PPLNS))
            throw new PoolStartupException(
                $"Merged-mining {role} pool '{pool.Id}' must use SOLO, PPS, PROP or PPLNS payment processing", pool.Id);
    }
}
