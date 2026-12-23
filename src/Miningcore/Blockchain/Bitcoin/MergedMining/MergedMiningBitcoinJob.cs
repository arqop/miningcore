using System.Globalization;
using Miningcore.Blockchain.Bitcoin.Configuration;
using Miningcore.Blockchain.Bitcoin.DaemonResponses;
using Miningcore.Configuration;
using Miningcore.Crypto;
using Miningcore.Extensions;
using Miningcore.Stratum;
using Miningcore.Time;
using Miningcore.Util;
using NBitcoin;
using NBitcoin.DataEncoders;

namespace Miningcore.Blockchain.Bitcoin.MergedMining;

public class MergedMiningShareResult
{
    internal bool PooledAdmissionFailed { get; set; }
    internal Share ParentReservation { get; set; }
    internal Share AuxiliaryReservation { get; set; }
    public Share Share { get; init; }
    public string ParentBlockHex { get; init; }
    public string ParentHeaderHex { get; init; }
    public string AuxPowHex { get; init; }
    public AuxBlockTemplate AuxiliaryBlockTemplate { get; init; }
    public double AuxiliaryDifficulty { get; init; }
    public string SecondaryAuxPowHex { get; init; }
    public AuxBlockTemplate SecondaryAuxiliaryBlockTemplate { get; init; }
    public double SecondaryAuxiliaryDifficulty { get; init; }
    public string TertiaryAuxPowHex { get; init; }
    public AuxBlockTemplate TertiaryAuxiliaryBlockTemplate { get; init; }
    public double TertiaryAuxiliaryDifficulty { get; init; }
    public string QuaternaryAuxPowHex { get; init; }
    public AuxBlockTemplate QuaternaryAuxiliaryBlockTemplate { get; init; }
    public double QuaternaryAuxiliaryDifficulty { get; init; }
    public string QuinaryAuxPowHex { get; init; }
    public AuxBlockTemplate QuinaryAuxiliaryBlockTemplate { get; init; }
    public double QuinaryAuxiliaryDifficulty { get; init; }
    public string SenaryAuxPowHex { get; init; }
    public AuxBlockTemplate SenaryAuxiliaryBlockTemplate { get; init; }
    public double SenaryAuxiliaryDifficulty { get; init; }
}

public class MergedMiningBitcoinJob : BitcoinJob
{
    private uint256 auxiliaryTargetValue;
    private uint256 secondaryAuxiliaryTargetValue;
    private int auxiliaryChainId;
    private int secondaryAuxiliaryChainId;
    private uint256 tertiaryAuxiliaryTargetValue;
    private int tertiaryAuxiliaryChainId;
    private uint256 quaternaryAuxiliaryTargetValue;
    private int quaternaryAuxiliaryChainId;
    private uint256 quinaryAuxiliaryTargetValue;
    private int quinaryAuxiliaryChainId;
    private uint256 senaryAuxiliaryTargetValue;
    private int senaryAuxiliaryChainId;
    private BitcoinTemplate.BitcoinNetworkParams mergedNetworkParams;

    public AuxBlockTemplate AuxiliaryBlockTemplate { get; protected set; }
    public double AuxiliaryDifficulty { get; private set; }
    public AuxBlockTemplate SecondaryAuxiliaryBlockTemplate { get; protected set; }
    public double SecondaryAuxiliaryDifficulty { get; private set; }
    public AuxBlockTemplate TertiaryAuxiliaryBlockTemplate { get; protected set; }
    public double TertiaryAuxiliaryDifficulty { get; private set; }
    public AuxBlockTemplate QuaternaryAuxiliaryBlockTemplate { get; protected set; }
    public double QuaternaryAuxiliaryDifficulty { get; private set; }
    public AuxBlockTemplate QuinaryAuxiliaryBlockTemplate { get; protected set; }
    public double QuinaryAuxiliaryDifficulty { get; private set; }
    public AuxBlockTemplate SenaryAuxiliaryBlockTemplate { get; protected set; }
    public double SenaryAuxiliaryDifficulty { get; private set; }

    internal override bool RequiresCleanJobsAfter(BitcoinJob previous) =>
        base.RequiresCleanJobsAfter(previous) || previous is not MergedMiningBitcoinJob merged ||
        MergedMiningBitcoinJobManager.ClassifyAuxiliaryTemplateChange(merged.AuxiliaryBlockTemplate,
            AuxiliaryBlockTemplate) != AuxiliaryTemplateChange.None;

    public void InitMerged(BlockTemplate blockTemplate, AuxBlockTemplate auxiliaryBlockTemplate, string jobId,
        PoolConfig pc, BitcoinPoolConfigExtra extraPoolConfig, ClusterConfig cc, IMasterClock clock,
        IDestination poolAddressDestination, Network network, bool isPoS, double shareMultiplier,
        IHashAlgorithm coinbaseHasher, IHashAlgorithm headerHasher, IHashAlgorithm blockHasher) =>
        InitMerged(blockTemplate, auxiliaryBlockTemplate, null,
            null, null, null, 3, 50, 117, 1, 16, jobId, pc, extraPoolConfig,
            cc, clock, poolAddressDestination, network, isPoS, shareMultiplier,
            coinbaseHasher, headerHasher, blockHasher);

    internal void InitMerged(BlockTemplate blockTemplate, AuxBlockTemplate auxiliaryBlockTemplate,
        AuxBlockTemplate secondaryAuxiliaryBlockTemplate, AuxBlockTemplate tertiaryAuxiliaryBlockTemplate,
        AuxBlockTemplate quaternaryAuxiliaryBlockTemplate, AuxBlockTemplate quinaryAuxiliaryBlockTemplate, int auxiliaryChainId, int secondaryAuxiliaryChainId, int tertiaryAuxiliaryChainId, int quaternaryAuxiliaryChainId, int quinaryAuxiliaryChainId, string jobId,
        PoolConfig pc, BitcoinPoolConfigExtra extraPoolConfig, ClusterConfig cc, IMasterClock clock,
        IDestination poolAddressDestination, Network network, bool isPoS, double shareMultiplier,
        IHashAlgorithm coinbaseHasher, IHashAlgorithm headerHasher, IHashAlgorithm blockHasher,
        BitcoinDirectCoinbaseTemplate directCoinbaseTemplate = null, bool? bip54CoinbaseEnabled = null,
        AuxBlockTemplate senaryAuxiliaryBlockTemplate = null, int senaryAuxiliaryChainId = 8260)
    {
        ArgumentNullException.ThrowIfNull(auxiliaryBlockTemplate);

        AuxiliaryBlockTemplate = auxiliaryBlockTemplate;
        SecondaryAuxiliaryBlockTemplate = secondaryAuxiliaryBlockTemplate;
        TertiaryAuxiliaryBlockTemplate = tertiaryAuxiliaryBlockTemplate;
        QuaternaryAuxiliaryBlockTemplate = quaternaryAuxiliaryBlockTemplate;
        QuinaryAuxiliaryBlockTemplate = quinaryAuxiliaryBlockTemplate;
        SenaryAuxiliaryBlockTemplate = senaryAuxiliaryBlockTemplate;
        this.auxiliaryChainId = auxiliaryChainId;
        this.secondaryAuxiliaryChainId = secondaryAuxiliaryChainId;
        this.tertiaryAuxiliaryChainId = tertiaryAuxiliaryChainId;
        this.quaternaryAuxiliaryChainId = quaternaryAuxiliaryChainId;
        this.quinaryAuxiliaryChainId = quinaryAuxiliaryChainId;
        this.senaryAuxiliaryChainId = senaryAuxiliaryChainId;

        var auxiliaryTarget = new Target(auxiliaryBlockTemplate.Bits.HexToByteArray());
        auxiliaryTargetValue = auxiliaryTarget.ToUInt256();
        AuxiliaryDifficulty = auxiliaryTarget.Difficulty;
        if(secondaryAuxiliaryBlockTemplate != null)
        {
            var secondaryTarget = new Target(secondaryAuxiliaryBlockTemplate.Bits.HexToByteArray());
            secondaryAuxiliaryTargetValue = secondaryTarget.ToUInt256();
            SecondaryAuxiliaryDifficulty = secondaryTarget.Difficulty;
        }
        if(tertiaryAuxiliaryBlockTemplate != null)
        {
            var tertiaryTarget = new Target(tertiaryAuxiliaryBlockTemplate.Bits.HexToByteArray());
            tertiaryAuxiliaryTargetValue = tertiaryTarget.ToUInt256();
            TertiaryAuxiliaryDifficulty = tertiaryTarget.Difficulty;
        }

        if(quaternaryAuxiliaryBlockTemplate != null)
        {
            var quaternaryTarget = new Target(quaternaryAuxiliaryBlockTemplate.Bits.HexToByteArray());
            quaternaryAuxiliaryTargetValue = quaternaryTarget.ToUInt256();
            QuaternaryAuxiliaryDifficulty = quaternaryTarget.Difficulty;
        }

        if(quinaryAuxiliaryBlockTemplate != null)
        {
            var quinaryTarget = new Target(quinaryAuxiliaryBlockTemplate.Bits.HexToByteArray());
            quinaryAuxiliaryTargetValue = quinaryTarget.ToUInt256();
            QuinaryAuxiliaryDifficulty = quinaryTarget.Difficulty;
        }
        if(senaryAuxiliaryBlockTemplate != null)
        {
            var senaryTarget = new Target(senaryAuxiliaryBlockTemplate.Bits.HexToByteArray());
            senaryAuxiliaryTargetValue = senaryTarget.ToUInt256();
            SenaryAuxiliaryDifficulty = senaryTarget.Difficulty;
        }

        var parentCoin = pc.Template.As<BitcoinTemplate>();
        mergedNetworkParams = parentCoin.GetNetwork(network.ChainName);

        base.InitDirect(blockTemplate, jobId, pc, extraPoolConfig, cc, clock,
            poolAddressDestination, network, isPoS, shareMultiplier,
            coinbaseHasher, headerHasher, blockHasher, directCoinbaseTemplate,
            bip54CoinbaseEnabled);
    }

    protected override Script GenerateScriptSigInitial()
    {
        var initial = base.GenerateScriptSigInitial().ToBytes();
        var commitment = SenaryAuxiliaryBlockTemplate != null
            ? AuxPowBuilder.BuildCoinbaseCommitment(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId,
                QuaternaryAuxiliaryBlockTemplate.Hash, quaternaryAuxiliaryChainId,
                QuinaryAuxiliaryBlockTemplate.Hash, quinaryAuxiliaryChainId,
                SenaryAuxiliaryBlockTemplate.Hash, senaryAuxiliaryChainId)
            : QuinaryAuxiliaryBlockTemplate != null
            ? AuxPowBuilder.BuildCoinbaseCommitment(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId,
                QuaternaryAuxiliaryBlockTemplate.Hash, quaternaryAuxiliaryChainId,
                QuinaryAuxiliaryBlockTemplate.Hash, quinaryAuxiliaryChainId)
            : QuaternaryAuxiliaryBlockTemplate != null
            ? AuxPowBuilder.BuildCoinbaseCommitment(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId,
                QuaternaryAuxiliaryBlockTemplate.Hash, quaternaryAuxiliaryChainId)
            : TertiaryAuxiliaryBlockTemplate != null
            ? AuxPowBuilder.BuildCoinbaseCommitment(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId)
            : SecondaryAuxiliaryBlockTemplate != null
                ? AuxPowBuilder.BuildCoinbaseCommitment(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                    SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId)
                : AuxPowBuilder.BuildCoinbaseCommitment(AuxiliaryBlockTemplate.Hash);
        var result = initial.Concat(commitment).ToArray();

        var totalScriptLength = result.Length + extraNoncePlaceHolderLength + scriptSigFinalBytes.Length;
        if(totalScriptLength > 100)
            throw new InvalidOperationException($"Merged-mining coinbase script is {totalScriptLength} bytes; maximum is 100 bytes");

        return new Script(result);
    }

    public MergedMiningShareResult ProcessShareMerged(StratumConnection worker, string extraNonce2,
        string nTime, string nonce, string versionBits = null)
    {
        ArgumentNullException.ThrowIfNull(worker);

        if(string.IsNullOrEmpty(extraNonce2))
            throw new StratumException(StratumError.Other, "missing extranonce2");
        if(string.IsNullOrEmpty(nTime))
            throw new StratumException(StratumError.Other, "missing ntime");
        if(string.IsNullOrEmpty(nonce))
            throw new StratumException(StratumError.Other, "missing nonce");

        var context = worker.ContextAs<MergedMiningBitcoinWorkerContext>();

        ProofHex.Require(extraNonce2, extraNoncePlaceHolderLength * 2 - context.ExtraNonce1.Length, "extraNonce2");
        ProofHex.Require(nTime, 8, "ntime");
        ProofHex.Require(nonce, 8, "nonce");
        if(nTime.Length != 8)
            throw new StratumException(StratumError.Other, "incorrect size of ntime");

        var nTimeInt = uint.Parse(nTime, NumberStyles.HexNumber);
        if(nTimeInt < BlockTemplate.CurTime || nTimeInt > ((DateTimeOffset) clock.Now).ToUnixTimeSeconds() + 7200)
            throw new StratumException(StratumError.Other, "ntime out of range");

        if(nonce.Length != 8)
            throw new StratumException(StratumError.Other, "incorrect size of nonce");

        var nonceInt = uint.Parse(nonce, NumberStyles.HexNumber);
        var versionBitsInt = ParseVersionBits(context.VersionRollingMask, versionBits);

        if(IsDuplicateSubmit(context.ExtraNonce1, extraNonce2, nTime, nonce, versionBitsInt))
            throw new StratumException(StratumError.DuplicateShare, "duplicate share");
        var result = ProcessShareMergedInternal(worker, extraNonce2, nTimeInt, nonceInt, versionBitsInt);
        if(!RegisterSubmit(context.ExtraNonce1, extraNonce2, nTime, nonce,
               versionBitsInt))
            throw new StratumException(StratumError.DuplicateShare, "duplicate share");

        return result;
    }

    private MergedMiningShareResult ProcessShareMergedInternal(StratumConnection worker, string extraNonce2,
        uint nTime, uint nonce, uint? versionBits)
    {
        var context = worker.ContextAs<MergedMiningBitcoinWorkerContext>();
        var coinbase = SerializeCoinbase(context.ExtraNonce1, extraNonce2);

        Span<byte> coinbaseHash = stackalloc byte[32];
        coinbaseHasher.Digest(coinbase, coinbaseHash);

        var headerBytes = SerializeHeader(coinbaseHash, nTime, nonce, context.VersionRollingMask, versionBits);
        Span<byte> headerHash = stackalloc byte[32];
        headerHasher.Digest(headerBytes, headerHash, (ulong) nTime, BlockTemplate, coin, mergedNetworkParams);

        var headerValue = new uint256(headerHash);
        var shareDiff = (double) new BigRational(BitcoinConstants.Diff1, headerHash.ToBigInteger()) * shareMultiplier;

        var isParentBlockCandidate = headerValue <= blockTargetValue;
        var isAuxiliaryBlockCandidate = headerValue <= auxiliaryTargetValue;
        var isSecondaryAuxiliaryBlockCandidate = SecondaryAuxiliaryBlockTemplate != null &&
            headerValue <= secondaryAuxiliaryTargetValue;
        var isTertiaryAuxiliaryBlockCandidate = TertiaryAuxiliaryBlockTemplate != null &&
            headerValue <= tertiaryAuxiliaryTargetValue;
        var isQuaternaryAuxiliaryBlockCandidate = QuaternaryAuxiliaryBlockTemplate != null &&
            headerValue <= quaternaryAuxiliaryTargetValue;
        var isQuinaryAuxiliaryBlockCandidate = QuinaryAuxiliaryBlockTemplate != null &&
            headerValue <= quinaryAuxiliaryTargetValue;
        var isSenaryAuxiliaryBlockCandidate = SenaryAuxiliaryBlockTemplate != null &&
            headerValue <= senaryAuxiliaryTargetValue;

        var stratumDifficulty = context.ValidateShareDifficulty(shareDiff,
            isParentBlockCandidate || isAuxiliaryBlockCandidate || isSecondaryAuxiliaryBlockCandidate || isTertiaryAuxiliaryBlockCandidate || isQuaternaryAuxiliaryBlockCandidate || isQuinaryAuxiliaryBlockCandidate || isSenaryAuxiliaryBlockCandidate, this);
        if(isParentBlockCandidate || isAuxiliaryBlockCandidate || isSecondaryAuxiliaryBlockCandidate || isTertiaryAuxiliaryBlockCandidate || isQuaternaryAuxiliaryBlockCandidate || isQuinaryAuxiliaryBlockCandidate || isSenaryAuxiliaryBlockCandidate)
        {
            var candidateDifficulty = new[] {
                isParentBlockCandidate ? Difficulty : double.PositiveInfinity,
                isAuxiliaryBlockCandidate ? AuxiliaryDifficulty : double.PositiveInfinity,
                isSecondaryAuxiliaryBlockCandidate ? SecondaryAuxiliaryDifficulty : double.PositiveInfinity,
                isTertiaryAuxiliaryBlockCandidate ? TertiaryAuxiliaryDifficulty : double.PositiveInfinity,
                isQuaternaryAuxiliaryBlockCandidate ? QuaternaryAuxiliaryDifficulty : double.PositiveInfinity,
                isQuinaryAuxiliaryBlockCandidate ? QuinaryAuxiliaryDifficulty : double.PositiveInfinity,
                isSenaryAuxiliaryBlockCandidate ? SenaryAuxiliaryDifficulty : double.PositiveInfinity,
            }.Min();
            stratumDifficulty = BitcoinShareCredit.ForCandidate(stratumDifficulty, candidateDifficulty * shareMultiplier);
        }

        var share = new Share
        {
            BlockHeight = BlockTemplate.Height,
            NetworkDifficulty = Difficulty,
            Difficulty = stratumDifficulty / shareMultiplier,
            ShareDifficulty = shareDiff,
            ActualDifficulty = shareDiff / shareMultiplier,
            IsBlockCandidate = isParentBlockCandidate,
        };

        string parentBlockHex = null;

        if(isParentBlockCandidate)
        {
            Span<byte> blockHash = stackalloc byte[32];
            blockHasher.Digest(headerBytes, blockHash, nTime);
            share.BlockHash = blockHash.ToHexString();
            parentBlockHex = SerializeBlock(headerBytes, coinbase).ToHexString();

            if(DirectCoinbaseSettlement != null)
            {
                share.SettlementMode = BitcoinDirectCoinbaseSettlement.Mode;
                share.GrossRewardSatoshis = DirectCoinbaseSettlement.GrossRewardSatoshis;
                share.DirectMinerRewardSatoshis = DirectCoinbaseSettlement.MinerRewardSatoshis;
                share.DirectMinerScriptPubKey = DirectCoinbaseSettlement.MinerScriptPubKey;
                share.DirectRecipientOutputs = DirectCoinbaseSettlement.SerializeRecipientOutputs();
                share.TransactionConfirmationData = new uint256(coinbaseHash).ToString();
            }
        }

        var auxPowHex = isAuxiliaryBlockCandidate
            ? BuildAuxiliaryProof(coinbase, headerBytes, 0)
            : null;
        var secondaryAuxPowHex = isSecondaryAuxiliaryBlockCandidate
            ? BuildAuxiliaryProof(coinbase, headerBytes, 1)
            : null;
        var tertiaryAuxPowHex = isTertiaryAuxiliaryBlockCandidate
            ? BuildAuxiliaryProof(coinbase, headerBytes, 2)
            : null;
        var quaternaryAuxPowHex = isQuaternaryAuxiliaryBlockCandidate
            ? BuildAuxiliaryProof(coinbase, headerBytes, 3)
            : null;
        var quinaryAuxPowHex = isQuinaryAuxiliaryBlockCandidate
            ? BuildAuxiliaryProof(coinbase, headerBytes, 4)
            : null;
        var senaryAuxPowHex = isSenaryAuxiliaryBlockCandidate
            ? BuildAuxiliaryProof(coinbase, headerBytes, 5)
            : null;

        return new MergedMiningShareResult
        {
            Share = share,
            ParentBlockHex = parentBlockHex,
            ParentHeaderHex = headerBytes.ToHexString(),
            AuxPowHex = auxPowHex,
            AuxiliaryBlockTemplate = AuxiliaryBlockTemplate,
            AuxiliaryDifficulty = AuxiliaryDifficulty,
            SecondaryAuxPowHex = secondaryAuxPowHex,
            SecondaryAuxiliaryBlockTemplate = SecondaryAuxiliaryBlockTemplate,
            SecondaryAuxiliaryDifficulty = SecondaryAuxiliaryDifficulty,
            TertiaryAuxPowHex = tertiaryAuxPowHex,
            TertiaryAuxiliaryBlockTemplate = TertiaryAuxiliaryBlockTemplate,
            TertiaryAuxiliaryDifficulty = TertiaryAuxiliaryDifficulty,
            QuaternaryAuxPowHex = quaternaryAuxPowHex,
            QuaternaryAuxiliaryBlockTemplate = QuaternaryAuxiliaryBlockTemplate,
            QuaternaryAuxiliaryDifficulty = QuaternaryAuxiliaryDifficulty,
            QuinaryAuxPowHex = quinaryAuxPowHex,
            QuinaryAuxiliaryBlockTemplate = QuinaryAuxiliaryBlockTemplate,
            QuinaryAuxiliaryDifficulty = QuinaryAuxiliaryDifficulty,
            SenaryAuxPowHex = senaryAuxPowHex,
            SenaryAuxiliaryBlockTemplate = SenaryAuxiliaryBlockTemplate,
            SenaryAuxiliaryDifficulty = SenaryAuxiliaryDifficulty,
        };
    }

    private string BuildAuxiliaryProof(byte[] coinbase, byte[] parentHeader, int childIndex)
    {
        if(SenaryAuxiliaryBlockTemplate != null)
        {
            var proofs = AuxPowBuilder.BuildChainProofs(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId,
                QuaternaryAuxiliaryBlockTemplate.Hash, quaternaryAuxiliaryChainId,
                QuinaryAuxiliaryBlockTemplate.Hash, quinaryAuxiliaryChainId,
                SenaryAuxiliaryBlockTemplate.Hash, senaryAuxiliaryChainId);
            var branch = childIndex switch
            {
                0 => (proofs.FirstBranch, proofs.FirstIndex),
                1 => (proofs.SecondBranch, proofs.SecondIndex),
                2 => (proofs.ThirdBranch, proofs.ThirdIndex),
                3 => (proofs.FourthBranch, proofs.FourthIndex),
                4 => (proofs.FifthBranch, proofs.FifthIndex),
                _ => (proofs.SixthBranch, proofs.SixthIndex),
            };
            return AuxPowBuilder.BuildAuxPow(coinbase, mt.Steps.ToArray(), parentHeader,
                branch.Item1, branch.Item2).ToHexString();
        }
        if(QuinaryAuxiliaryBlockTemplate != null)
        {
            var proofs = AuxPowBuilder.BuildChainProofs(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId,
                QuaternaryAuxiliaryBlockTemplate.Hash, quaternaryAuxiliaryChainId,
                QuinaryAuxiliaryBlockTemplate.Hash, quinaryAuxiliaryChainId);
            var branch = childIndex switch
            {
                0 => (proofs.FirstBranch, proofs.FirstIndex),
                1 => (proofs.SecondBranch, proofs.SecondIndex),
                2 => (proofs.ThirdBranch, proofs.ThirdIndex),
                3 => (proofs.FourthBranch, proofs.FourthIndex),
                _ => (proofs.FifthBranch, proofs.FifthIndex),
            };
            return AuxPowBuilder.BuildAuxPow(coinbase, mt.Steps.ToArray(), parentHeader,
                branch.Item1, branch.Item2).ToHexString();
        }
        if(QuaternaryAuxiliaryBlockTemplate != null)
        {
            var proofs = AuxPowBuilder.BuildChainProofs(AuxiliaryBlockTemplate.Hash, auxiliaryChainId,
                SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId,
                TertiaryAuxiliaryBlockTemplate.Hash, tertiaryAuxiliaryChainId,
                QuaternaryAuxiliaryBlockTemplate.Hash, quaternaryAuxiliaryChainId);
            var branch = childIndex switch
            {
                0 => (proofs.FirstBranch, proofs.FirstIndex),
                1 => (proofs.SecondBranch, proofs.SecondIndex),
                2 => (proofs.ThirdBranch, proofs.ThirdIndex),
                _ => (proofs.FourthBranch, proofs.FourthIndex),
            };
            return AuxPowBuilder.BuildAuxPow(coinbase, mt.Steps.ToArray(), parentHeader, branch.Item1, branch.Item2).ToHexString();
        }
        if(TertiaryAuxiliaryBlockTemplate != null)
        {
            var proofs = AuxPowBuilder.BuildChainProofs(AuxiliaryBlockTemplate.Hash,
                auxiliaryChainId, SecondaryAuxiliaryBlockTemplate.Hash,
                secondaryAuxiliaryChainId, TertiaryAuxiliaryBlockTemplate.Hash,
                tertiaryAuxiliaryChainId);
            var branch = childIndex switch
            {
                0 => (proofs.FirstBranch, proofs.FirstIndex),
                1 => (proofs.SecondBranch, proofs.SecondIndex),
                _ => (proofs.ThirdBranch, proofs.ThirdIndex),
            };
            return AuxPowBuilder.BuildAuxPow(coinbase, mt.Steps.ToArray(), parentHeader,
                branch.Item1, branch.Item2).ToHexString();
        }
        if(SecondaryAuxiliaryBlockTemplate == null)
            return AuxPowBuilder.BuildAuxPow(coinbase, mt.Steps.ToArray(), parentHeader)
                .ToHexString();
        var twoProofs = AuxPowBuilder.BuildChainProofs(AuxiliaryBlockTemplate.Hash,
            auxiliaryChainId, SecondaryAuxiliaryBlockTemplate.Hash, secondaryAuxiliaryChainId);
        var twoBranch = childIndex == 1
            ? (twoProofs.SecondBranch, twoProofs.SecondIndex)
            : (twoProofs.FirstBranch, twoProofs.FirstIndex);
        return AuxPowBuilder.BuildAuxPow(coinbase, mt.Steps.ToArray(), parentHeader,
            twoBranch.Item1, twoBranch.Item2).ToHexString();
    }
}
