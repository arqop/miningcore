namespace Miningcore.Blockchain.Bitcoin.MergedMining;

public class MergedMiningBitcoinWorkerContext : BitcoinWorkerContext
{
    public string AuxiliaryMiner { get; set; }
    public string SecondaryAuxiliaryMiner { get; set; }
    public string TertiaryAuxiliaryMiner { get; set; }
    public string QuaternaryAuxiliaryMiner { get; set; }
    public string QuinaryAuxiliaryMiner { get; set; }
    public string SenaryAuxiliaryMiner { get; set; }
}
