namespace Miningcore.Blockchain.Bitcoin.Configuration;

/// <summary>
/// Configures auxiliary proof-of-work mining from a Bitcoin-family parent pool.
/// </summary>
public class MergedMiningConfig
{
    /// <summary>
    /// Enables merged mining for the parent pool.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Miningcore pool id of the auxiliary chain, for example "dogecoin".
    /// </summary>
    public string AuxPoolId { get; set; }

    /// <summary>Expected auxiliary coin symbol for daemon/template preflight.</summary>
    public string AuxiliarySymbol { get; set; }

    /// <summary>Optional expected chain ID returned by legacy getauxblock.</summary>
    public int? AuxiliaryChainId { get; set; } = 3;

    /// <summary>Optional second AuxPoW child included in the same parent job.</summary>
    public string SecondaryAuxPoolId { get; set; }
    public string SecondaryAddressParameter { get; set; } = "trc";
    public string SecondaryAuxiliarySymbol { get; set; } = "TRC";
    public int? SecondaryAuxiliaryChainId { get; set; } = 50;
    /// <summary>Use legacy wallet-backed getauxblock for the secondary child; false uses createauxblock/submitauxblock.</summary>
    public bool SecondaryLegacyGetAuxBlock { get; set; } = true;
    public string TertiaryAuxPoolId { get; set; }
    public string TertiaryAddressParameter { get; set; } = "uno";
    public string TertiaryAuxiliarySymbol { get; set; } = "UNO";
    public int? TertiaryAuxiliaryChainId { get; set; } = 117;
    public string QuaternaryAuxPoolId { get; set; }
    public string QuaternaryAddressParameter { get; set; } = "nmc";
    public string QuaternaryAuxiliarySymbol { get; set; } = "NMC";
    public int? QuaternaryAuxiliaryChainId { get; set; } = 1;
    public bool QuaternaryLegacyGetAuxBlock { get; set; }
    public string QuinaryAuxPoolId { get; set; }
    public string QuinaryAddressParameter { get; set; } = "clc2";
    public string QuinaryAuxiliarySymbol { get; set; } = "CLC2";
    public int? QuinaryAuxiliaryChainId { get; set; } = 16;
    public bool QuinaryLegacyGetAuxBlock { get; set; }
    public string SenaryAuxPoolId { get; set; }
    public string SenaryAddressParameter { get; set; } = "dgco";
    public string SenaryAuxiliarySymbol { get; set; } = "DGCO";
    public int? SenaryAuxiliaryChainId { get; set; } = 8260;
    public bool SenaryLegacyGetAuxBlock { get; set; }
    /// <summary>Keep the parent pool available when this child temporarily cannot provide an AuxPoW template.</summary>
    public bool SenaryOptional { get; set; }

    /// <summary>
    /// Password control variable used by miners to supply their auxiliary payout address.
    /// Example: d=65536;mydoge=MYDOGE_ADDRESS
    /// </summary>
    public string AddressParameter { get; set; } = "doge";

    /// <summary>
    /// Require every authorised worker to have a valid auxiliary payout beneficiary.
    /// If omitted, each enabled child uses its configured auxiliary pool wallet.
    /// </summary>
    public bool RequireAuxAddress { get; set; } = true;
    public int RouteRevision { get; set; } = 1;

    /// <summary>
    /// Use the legacy wallet-backed getauxblock RPC for template creation
    /// and block submission instead of createauxblock/submitauxblock.
    /// </summary>
    public bool LegacyGetAuxBlock { get; set; }

    /// <summary>
    /// Timeout in milliseconds for recurring auxiliary template refreshes after startup.
    /// The startup sync check still uses a longer timeout so a healthy but slow auxiliary
    /// daemon can seed the first combined job.
    /// </summary>
    public int AuxiliaryTemplatePollTimeoutMs { get; set; } = 500;

    /// <summary>
    /// Legacy compatibility setting. Block candidates are now persisted synchronously on the
    /// submitting node; this acknowledgement is no longer required.
    /// </summary>
    [Obsolete("Merged-mining block candidates are synchronously persisted")]
    public bool AcceptNonDurableBlockDelivery { get; set; }
}

/// <summary>
/// Projection used to read the merged-mining section from a pool's extension data
/// without changing the existing Bitcoin pool configuration contract.
/// </summary>
public class MergedMiningPoolConfigExtra
{
    public MergedMiningConfig MergedMining { get; set; }
}
