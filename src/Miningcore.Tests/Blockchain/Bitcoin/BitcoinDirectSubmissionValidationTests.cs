using System;
using System.IO;
using Miningcore.Blockchain.Bitcoin;
using Miningcore.Extensions;
using NBitcoin;
using Xunit;

namespace Miningcore.Tests.Blockchain.Bitcoin;

public class BitcoinDirectSubmissionValidationTests
{
    [Fact]
    public void ValidLegacyBlock_RemainsAccepted()
    {
        var payload = BitcoinDirectSubmissionTestData.Create();
        BitcoinDirectSubmission.ValidatePayload(payload.BlockHex, payload.BlockHash, payload.CoinbaseTxId);
    }

    [Fact]
    public void PayloadValidation_RejectsMerkleMismatchDuplicateTransactionsAndTrailingBytes()
    {
        var original = BitcoinDirectSubmissionTestData.Create();
        var block = Block.Parse(original.BlockHex, Network.RegTest);
        block.Header.HashMerkleRoot = uint256.One;
        Assert.Throws<InvalidDataException>(() => BitcoinDirectSubmission.ValidatePayload(
            block.ToBytes().ToHexString(), block.GetHash().ToString(), original.CoinbaseTxId));

        block = Block.Parse(original.BlockHex, Network.RegTest);
        block.Transactions.Add(block.Transactions[0].Clone());
        block.UpdateMerkleRoot();
        Assert.Throws<InvalidDataException>(() => BitcoinDirectSubmission.ValidatePayload(
            block.ToBytes().ToHexString(), block.GetHash().ToString(), original.CoinbaseTxId));

        Assert.Throws<InvalidDataException>(() => BitcoinDirectSubmission.ValidatePayload(
            original.BlockHex + "00", original.BlockHash, original.CoinbaseTxId));
    }

    [Fact]
    public void PayloadValidation_RejectsWitnessDataWithoutCoinbaseCommitment()
    {
        var payload = BitcoinDirectSubmissionTestData.Create();
        var block = Block.Parse(payload.BlockHex, Network.RegTest);
        var transaction = Network.RegTest.CreateTransaction();
        transaction.Inputs.Add(new TxIn(new OutPoint(uint256.One, 0)));
        transaction.Inputs[0].WitScript = new WitScript(new byte[] { 1, 1, 1 });
        transaction.Outputs.Add(Money.Coins(1), new Key().PubKey.Hash);
        block.Transactions.Add(transaction);
        block.UpdateMerkleRoot();

        Assert.Throws<InvalidDataException>(() => BitcoinDirectSubmission.ValidatePayload(
            block.ToBytes().ToHexString(), block.GetHash().ToString(), payload.CoinbaseTxId));
    }
}
