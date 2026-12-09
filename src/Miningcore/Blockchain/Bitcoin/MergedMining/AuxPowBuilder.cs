using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Linq;
using Miningcore.Extensions;

namespace Miningcore.Blockchain.Bitcoin.MergedMining;

internal static class AuxPowBuilder
{
    private static readonly byte[] MergedMiningHeader = { 0xfa, 0xbe, 0x6d, 0x6d };

    public static byte[] BuildCoinbaseCommitment(string auxiliaryBlockHash)
    {
        if(string.IsNullOrEmpty(auxiliaryBlockHash) || auxiliaryBlockHash.Length != 64)
            throw new ArgumentException("Auxiliary block hash must contain exactly 32 bytes", nameof(auxiliaryBlockHash));

        var hashBytes = auxiliaryBlockHash.HexToByteArray();
        var result = new byte[MergedMiningHeader.Length + hashBytes.Length + sizeof(uint) + sizeof(uint)];
        var offset = 0;

        MergedMiningHeader.CopyTo(result, offset);
        offset += MergedMiningHeader.Length;

        hashBytes.CopyTo(result, offset);
        offset += hashBytes.Length;

        // A single auxiliary chain has a one-leaf chain merkle tree and index zero.
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 1);
        offset += sizeof(uint);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 0);

        return result;
    }

    public static byte[] BuildCoinbaseCommitment(string firstHash, int firstChainId,
        string secondHash, int secondChainId)
    {
        var proof = BuildChainProofs(firstHash, firstChainId, secondHash, secondChainId);
        var result = new byte[MergedMiningHeader.Length + 32 + sizeof(uint) + sizeof(uint)];
        var offset = 0;
        MergedMiningHeader.CopyTo(result, offset);
        offset += MergedMiningHeader.Length;
        proof.Root.CopyTo(result, offset);
        offset += proof.Root.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 2);
        offset += sizeof(uint);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 0);
        return result;
    }

    public static (byte[] Root, byte[][] FirstBranch, int FirstIndex, byte[][] SecondBranch, int SecondIndex)
        BuildChainProofs(string firstHash, int firstChainId, string secondHash, int secondChainId)
    {
        if(string.IsNullOrEmpty(firstHash) || firstHash.Length != 64 ||
           string.IsNullOrEmpty(secondHash) || secondHash.Length != 64)
            throw new ArgumentException("Auxiliary block hashes must contain exactly 32 bytes");
        if(firstChainId == secondChainId)
            throw new ArgumentException("Auxiliary chains must have different chain IDs");

        const uint nonce = 0;
        const int height = 1;
        var firstIndex = GetExpectedIndex(nonce, (uint) firstChainId, height);
        var secondIndex = GetExpectedIndex(nonce, (uint) secondChainId, height);
        if(firstIndex == secondIndex)
            throw new InvalidOperationException("Auxiliary chain IDs collide in the two-chain AuxPoW tree");

        var first = firstHash.HexToByteArray();
        var second = secondHash.HexToByteArray();
        var leaves = new byte[2][];
        leaves[firstIndex] = first;
        leaves[secondIndex] = second;
        var root = DoubleSha256(leaves[0].Concat(leaves[1]).ToArray());
        return (root,
            new[] { leaves[1 - firstIndex] }, firstIndex,
            new[] { leaves[1 - secondIndex] }, secondIndex);
    }

    private static int GetExpectedIndex(uint nonce, uint chainId, int height)
    {
        uint rand = nonce;
        rand = rand * 1103515245 + 12345;
        rand += chainId;
        rand = rand * 1103515245 + 12345;
        return (int) (rand % (1u << height));
    }

    public static byte[] BuildAuxPow(byte[] parentCoinbase, IReadOnlyCollection<byte[]> parentMerkleBranch,
        byte[] parentHeader)
        => BuildAuxPow(parentCoinbase, parentMerkleBranch, parentHeader,
            Array.Empty<byte[]>(), 0);

    public static byte[] BuildAuxPow(byte[] parentCoinbase, IReadOnlyCollection<byte[]> parentMerkleBranch,
        byte[] parentHeader, IReadOnlyCollection<byte[]> chainMerkleBranch, int chainIndex)
    {
        ArgumentNullException.ThrowIfNull(parentCoinbase);
        ArgumentNullException.ThrowIfNull(parentMerkleBranch);
        ArgumentNullException.ThrowIfNull(parentHeader);
        ArgumentNullException.ThrowIfNull(chainMerkleBranch);

        if(parentHeader.Length != 80)
            throw new ArgumentException("Parent block header must contain exactly 80 bytes", nameof(parentHeader));

        foreach(var step in parentMerkleBranch)
        {
            if(step is not { Length: 32 })
                throw new ArgumentException("Every parent merkle branch step must contain exactly 32 bytes", nameof(parentMerkleBranch));
        }
        foreach(var step in chainMerkleBranch)
        {
            if(step is not { Length: 32 })
                throw new ArgumentException("Every chain merkle branch step must contain exactly 32 bytes", nameof(chainMerkleBranch));
        }

        using var stream = new MemoryStream();

        // CMerkleTx::tx
        stream.Write(parentCoinbase);

        // CMerkleTx::hashBlock. Dogecoin does not use this field during AuxPoW
        // validation, but serialising the actual parent SHA256d hash is canonical.
        stream.Write(DoubleSha256(parentHeader));

        // CMerkleTx::vMerkleBranch and nIndex. The parent coinbase is transaction zero.
        WriteCompactSize(stream, (ulong) parentMerkleBranch.Count);
        foreach(var step in parentMerkleBranch)
            stream.Write(step);
        WriteInt32(stream, 0);

        // CAuxPow::vChainMerkleBranch and nChainIndex.
        WriteCompactSize(stream, (ulong) chainMerkleBranch.Count);
        foreach(var step in chainMerkleBranch)
            stream.Write(step);
        WriteInt32(stream, chainIndex);

        // CAuxPow::parentBlock (CPureBlockHeader)
        stream.Write(parentHeader);

        return stream.ToArray();
    }

    private static byte[] DoubleSha256(byte[] data)
    {
        using var sha256 = SHA256.Create();
        var first = sha256.ComputeHash(data);
        return sha256.ComputeHash(first);
    }

    private static void WriteInt32(Stream stream, int value)
    {
        Span<byte> buffer = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        stream.Write(buffer);
    }

    private static void WriteCompactSize(Stream stream, ulong value)
    {
        Span<byte> buffer = stackalloc byte[sizeof(ulong)];

        if(value < 253)
        {
            stream.WriteByte((byte) value);
        }
        else if(value <= ushort.MaxValue)
        {
            stream.WriteByte(253);
            BinaryPrimitives.WriteUInt16LittleEndian(buffer, (ushort) value);
            stream.Write(buffer[..sizeof(ushort)]);
        }
        else if(value <= uint.MaxValue)
        {
            stream.WriteByte(254);
            BinaryPrimitives.WriteUInt32LittleEndian(buffer, (uint) value);
            stream.Write(buffer[..sizeof(uint)]);
        }
        else
        {
            stream.WriteByte(255);
            BinaryPrimitives.WriteUInt64LittleEndian(buffer, value);
            stream.Write(buffer);
        }
    }
}
