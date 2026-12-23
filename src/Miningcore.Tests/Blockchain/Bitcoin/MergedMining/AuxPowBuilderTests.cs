using System;
using System.Buffers.Binary;
using System.Linq;
using System.Security.Cryptography;
using Miningcore.Blockchain.Bitcoin.MergedMining;
using Miningcore.Extensions;
using Xunit;

namespace Miningcore.Tests.Blockchain.Bitcoin.MergedMining;

public class AuxPowBuilderTests
{
    [Fact]
    public void BuildCoinbaseCommitment_UsesDogecoinAuxPowLayout()
    {
        const string auxiliaryHash = "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f";

        var result = AuxPowBuilder.BuildCoinbaseCommitment(auxiliaryHash);

        Assert.Equal(
            "fabe6d6d" + auxiliaryHash + "0100000000000000",
            result.ToHexString());
    }

    [Fact]
    public void BuildCoinbaseCommitment_RejectsInvalidHashLength()
    {
        Assert.Throws<ArgumentException>(() => AuxPowBuilder.BuildCoinbaseCommitment("abcd"));
    }

    [Fact]
    public void BuildChainProofs_UsesFourLeafTreeForSameParityChainIds()
    {
        const string firstHash = "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f";
        const string secondHash = "101112131415161718191a1b1c1d1e1f000102030405060708090a0b0c0d0e0f";

        // Mydogecoin (417) and Worldcoin (8287) both map to one leaf in a
        // two-leaf tree. A four-leaf tree keeps their indices distinct.
        var proof = AuxPowBuilder.BuildChainProofs(firstHash, 417, secondHash, 8287);
        var commitment = AuxPowBuilder.BuildCoinbaseCommitment(firstHash, 417,
            secondHash, 8287);

        Assert.NotEqual(proof.FirstIndex, proof.SecondIndex);
        Assert.Equal(2, proof.FirstBranch.Length);
        Assert.Equal(2, proof.SecondBranch.Length);
        Assert.Equal(proof.Root, ReconstructRoot(firstHash, proof.FirstBranch, proof.FirstIndex));
        Assert.Equal(proof.Root, ReconstructRoot(secondHash, proof.SecondBranch, proof.SecondIndex));
        Assert.Equal(proof.Root.Reverse().ToArray(), commitment.AsSpan(4, 32).ToArray());
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(commitment.AsSpan(36, 4)));
    }

    private static byte[] ReconstructRoot(string hash, byte[][] branch, int index)
    {
        var current = hash.HexToByteArray();
        Array.Reverse(current);
        using var sha256 = SHA256.Create();
        foreach(var step in branch)
        {
            var pair = (index & 1) == 0
                ? current.Concat(step).ToArray()
                : step.Concat(current).ToArray();
            current = sha256.ComputeHash(sha256.ComputeHash(pair));
            index >>= 1;
        }
        return current;
    }

    [Fact]
    public void BuildChainProofs_UsesInternalHashByteOrderForThreeAndFourChildren()
    {
        const string first = "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f";
        const string second = "101112131415161718191a1b1c1d1e1f000102030405060708090a0b0c0d0e0f";
        const string third = "202122232425262728292a2b2c2d2e2f303132333435363738393a3b3c3d3e3f";
        const string fourth = "303132333435363738393a3b3c3d3e3f202122232425262728292a2b2c2d2e2f";

        var three = AuxPowBuilder.BuildChainProofs(first, 417, second, 8287, third, 2);
        Assert.Equal(three.Root, ReconstructRoot(first, three.FirstBranch, three.FirstIndex));
        Assert.Equal(three.Root, ReconstructRoot(second, three.SecondBranch, three.SecondIndex));
        Assert.Equal(three.Root, ReconstructRoot(third, three.ThirdBranch, three.ThirdIndex));
        var threeCommitment = AuxPowBuilder.BuildCoinbaseCommitment(first, 417, second, 8287, third, 2);
        Assert.Equal(three.Root.Reverse().ToArray(), threeCommitment.AsSpan(4, 32).ToArray());
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(threeCommitment.AsSpan(36, 4)));

        var four = AuxPowBuilder.BuildChainProofs(first, 417, second, 8287, third, 2, fourth, 4);
        Assert.Equal(four.Root, ReconstructRoot(first, four.FirstBranch, four.FirstIndex));
        Assert.Equal(four.Root, ReconstructRoot(second, four.SecondBranch, four.SecondIndex));
        Assert.Equal(four.Root, ReconstructRoot(third, four.ThirdBranch, four.ThirdIndex));
        Assert.Equal(four.Root, ReconstructRoot(fourth, four.FourthBranch, four.FourthIndex));
        var fourCommitment = AuxPowBuilder.BuildCoinbaseCommitment(first, 417, second, 8287, third, 2, fourth, 4);
        Assert.Equal(four.Root.Reverse().ToArray(), fourCommitment.AsSpan(4, 32).ToArray());
        Assert.Equal(8u, BinaryPrimitives.ReadUInt32LittleEndian(fourCommitment.AsSpan(36, 4)));
    }

    [Fact]
    public void BuildChainProofs_UsesThirtyTwoLeafTreeForSixChildrenIncludingDgco()
    {
        const string first = "000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f";
        const string second = "101112131415161718191a1b1c1d1e1f000102030405060708090a0b0c0d0e0f";
        const string third = "202122232425262728292a2b2c2d2e2f303132333435363738393a3b3c3d3e3f";
        const string fourth = "303132333435363738393a3b3c3d3e3f202122232425262728292a2b2c2d2e2f";
        const string fifth = "404142434445464748494a4b4c4d4e4f505152535455565758595a5b5c5d5e5f";
        const string sixth = "505152535455565758595a5b5c5d5e5f404142434445464748494a4b4c4d4e4f";

        var proof = AuxPowBuilder.BuildChainProofs(first, 3, second, 50, third, 117,
            fourth, 1, fifth, 16, sixth, 8260);
        var commitment = AuxPowBuilder.BuildCoinbaseCommitment(first, 3, second, 50,
            third, 117, fourth, 1, fifth, 16, sixth, 8260);

        Assert.Equal(6, new[] { proof.FirstIndex, proof.SecondIndex, proof.ThirdIndex,
            proof.FourthIndex, proof.FifthIndex, proof.SixthIndex }.Distinct().Count());
        Assert.Equal(proof.Root, ReconstructRoot(first, proof.FirstBranch, proof.FirstIndex));
        Assert.Equal(proof.Root, ReconstructRoot(second, proof.SecondBranch, proof.SecondIndex));
        Assert.Equal(proof.Root, ReconstructRoot(third, proof.ThirdBranch, proof.ThirdIndex));
        Assert.Equal(proof.Root, ReconstructRoot(fourth, proof.FourthBranch, proof.FourthIndex));
        Assert.Equal(proof.Root, ReconstructRoot(fifth, proof.FifthBranch, proof.FifthIndex));
        Assert.Equal(proof.Root, ReconstructRoot(sixth, proof.SixthBranch, proof.SixthIndex));
        Assert.Equal(proof.Root.Reverse().ToArray(), commitment.AsSpan(4, 32).ToArray());
        Assert.Equal(32u, BinaryPrimitives.ReadUInt32LittleEndian(commitment.AsSpan(36, 4)));
    }

    [Fact]
    public void BuildAuxPow_SerializesCanonicalSingleChainProof()
    {
        var coinbase = new byte[] { 0x01, 0x02, 0x03 };
        var branchStep = Enumerable.Repeat((byte) 0x11, 32).ToArray();
        var header = Enumerable.Range(0, 80).Select(x => (byte) x).ToArray();

        var result = AuxPowBuilder.BuildAuxPow(coinbase, new[] { branchStep }, header);

        var offset = 0;
        Assert.Equal(coinbase, result.AsSpan(offset, coinbase.Length).ToArray());
        offset += coinbase.Length;

        using var sha256 = SHA256.Create();
        var expectedParentHash = sha256.ComputeHash(sha256.ComputeHash(header));
        Assert.Equal(expectedParentHash, result.AsSpan(offset, 32).ToArray());
        offset += 32;

        Assert.Equal(1, result[offset++]);
        Assert.Equal(branchStep, result.AsSpan(offset, 32).ToArray());
        offset += 32;

        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(offset, 4)));
        offset += 4;

        Assert.Equal(0, result[offset++]);
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(result.AsSpan(offset, 4)));
        offset += 4;

        Assert.Equal(header, result.AsSpan(offset, 80).ToArray());
        offset += 80;

        Assert.Equal(result.Length, offset);
    }

    [Fact]
    public void BuildAuxPow_RejectsNonHeaderInput()
    {
        Assert.Throws<ArgumentException>(() =>
            AuxPowBuilder.BuildAuxPow(Array.Empty<byte>(), Array.Empty<byte[]>(), new byte[79]));
    }
}
