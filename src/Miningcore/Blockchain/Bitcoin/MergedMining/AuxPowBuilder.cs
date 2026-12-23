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
        CopyCoinbaseRoot(proof.Root, result, offset);
        offset += proof.Root.Length;
        // A four-leaf tree avoids deterministic index collisions for chain IDs
        // that share the same low bit (for example Mydogecoin 417 and Worldcoin 8287).
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 4);
        offset += sizeof(uint);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 0);
        return result;
    }

    public static byte[] BuildCoinbaseCommitment(string firstHash, int firstChainId,
        string secondHash, int secondChainId, string thirdHash, int thirdChainId)
    {
        var proof = BuildChainProofs(firstHash, firstChainId, secondHash, secondChainId,
            thirdHash, thirdChainId);
        var result = new byte[MergedMiningHeader.Length + 32 + sizeof(uint) + sizeof(uint)];
        var offset = 0;
        MergedMiningHeader.CopyTo(result, offset);
        offset += MergedMiningHeader.Length;
        CopyCoinbaseRoot(proof.Root, result, offset);
        offset += proof.Root.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 4);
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
        const int height = 2;
        var firstIndex = GetExpectedIndex(nonce, (uint) firstChainId, height);
        var secondIndex = GetExpectedIndex(nonce, (uint) secondChainId, height);
        if(firstIndex == secondIndex)
            throw new InvalidOperationException("Auxiliary chain IDs collide in the four-leaf AuxPoW tree");

        var first = AuxiliaryHashToInternalBytes(firstHash);
        var second = AuxiliaryHashToInternalBytes(secondHash);
        var leaves = Enumerable.Range(0, 4).Select(_ => new byte[32]).ToArray();
        leaves[firstIndex] = first;
        leaves[secondIndex] = second;
        var level1 = new[]
        {
            DoubleSha256(leaves[0].Concat(leaves[1]).ToArray()),
            DoubleSha256(leaves[2].Concat(leaves[3]).ToArray()),
        };
        var root = DoubleSha256(level1[0].Concat(level1[1]).ToArray());
        byte[][] BranchFor(int index) => new[]
        {
            leaves[index ^ 1],
            level1[(index >> 1) ^ 1],
        };
        return (root,
            BranchFor(firstIndex), firstIndex,
            BranchFor(secondIndex), secondIndex);
    }

    public static (byte[] Root, byte[][] FirstBranch, int FirstIndex,
        byte[][] SecondBranch, int SecondIndex, byte[][] ThirdBranch, int ThirdIndex)
        BuildChainProofs(string firstHash, int firstChainId, string secondHash,
            int secondChainId, string thirdHash, int thirdChainId)
    {
        var hashes = new[] { firstHash, secondHash, thirdHash };
        if(hashes.Any(hash => string.IsNullOrEmpty(hash) || hash.Length != 64))
            throw new ArgumentException("Auxiliary block hashes must contain exactly 32 bytes");
        var chainIds = new[] { firstChainId, secondChainId, thirdChainId };
        if(chainIds.Distinct().Count() != chainIds.Length)
            throw new ArgumentException("Auxiliary chains must have different chain IDs");

        const uint nonce = 0;
        const int height = 2;
        var indices = chainIds.Select(chainId =>
            GetExpectedIndex(nonce, (uint) chainId, height)).ToArray();
        if(indices.Distinct().Count() != indices.Length)
            throw new InvalidOperationException("Auxiliary chain IDs collide in the four-leaf AuxPoW tree");

        var leaves = Enumerable.Range(0, 4).Select(_ => new byte[32]).ToArray();
        for(var i = 0; i < hashes.Length; i++)
            leaves[indices[i]] = AuxiliaryHashToInternalBytes(hashes[i]);
        var level1 = new[]
        {
            DoubleSha256(leaves[0].Concat(leaves[1]).ToArray()),
            DoubleSha256(leaves[2].Concat(leaves[3]).ToArray()),
        };
        var root = DoubleSha256(level1[0].Concat(level1[1]).ToArray());
        byte[][] BranchFor(int index) => new[]
        {
            leaves[index ^ 1],
            level1[(index >> 1) ^ 1],
        };
        return (root,
            BranchFor(indices[0]), indices[0],
            BranchFor(indices[1]), indices[1],
            BranchFor(indices[2]), indices[2]);
    }

    public static byte[] BuildCoinbaseCommitment(string firstHash, int firstChainId, string secondHash, int secondChainId, string thirdHash, int thirdChainId, string fourthHash, int fourthChainId)
    {
        var proof = BuildChainProofs(firstHash, firstChainId, secondHash, secondChainId, thirdHash, thirdChainId, fourthHash, fourthChainId);
        var result = new byte[MergedMiningHeader.Length + 32 + sizeof(uint) + sizeof(uint)];
        var offset = 0;
        MergedMiningHeader.CopyTo(result, offset); offset += MergedMiningHeader.Length;
        CopyCoinbaseRoot(proof.Root, result, offset); offset += proof.Root.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 8); offset += sizeof(uint);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 0);
        return result;
    }

    public static (byte[] Root, byte[][] FirstBranch, int FirstIndex, byte[][] SecondBranch, int SecondIndex, byte[][] ThirdBranch, int ThirdIndex, byte[][] FourthBranch, int FourthIndex)
        BuildChainProofs(string firstHash, int firstChainId, string secondHash, int secondChainId, string thirdHash, int thirdChainId, string fourthHash, int fourthChainId)
    {
        var hashes = new[] { firstHash, secondHash, thirdHash, fourthHash };
        if(hashes.Any(hash => string.IsNullOrEmpty(hash) || hash.Length != 64)) throw new ArgumentException("Auxiliary block hashes must contain exactly 32 bytes");
        var ids = new[] { firstChainId, secondChainId, thirdChainId, fourthChainId };
        if(ids.Distinct().Count() != ids.Length) throw new ArgumentException("Auxiliary chains must have different chain IDs");
        const uint nonce = 0; const int height = 3;
        var indices = ids.Select(id => GetExpectedIndex(nonce, (uint) id, height)).ToArray();
        if(indices.Distinct().Count() != indices.Length) throw new InvalidOperationException("Auxiliary chain IDs collide in the eight-leaf AuxPoW tree");
        var leaves = Enumerable.Range(0, 8).Select(_ => new byte[32]).ToArray();
        for(var i = 0; i < hashes.Length; i++) leaves[indices[i]] = AuxiliaryHashToInternalBytes(hashes[i]);
        var level1 = Enumerable.Range(0, 4).Select(i => DoubleSha256(leaves[i*2].Concat(leaves[i*2+1]).ToArray())).ToArray();
        var level2 = Enumerable.Range(0, 2).Select(i => DoubleSha256(level1[i*2].Concat(level1[i*2+1]).ToArray())).ToArray();
        var root = DoubleSha256(level2[0].Concat(level2[1]).ToArray());
        byte[][] Branch(int index) => new[] { leaves[index ^ 1], level1[(index >> 1) ^ 1], level2[(index >> 2) ^ 1] };
        return (root, Branch(indices[0]), indices[0], Branch(indices[1]), indices[1], Branch(indices[2]), indices[2], Branch(indices[3]), indices[3]);
    }

    public static byte[] BuildCoinbaseCommitment(string firstHash, int firstChainId,
        string secondHash, int secondChainId, string thirdHash, int thirdChainId,
        string fourthHash, int fourthChainId, string fifthHash, int fifthChainId)
    {
        var proof = BuildChainProofs(firstHash, firstChainId, secondHash, secondChainId,
            thirdHash, thirdChainId, fourthHash, fourthChainId, fifthHash, fifthChainId);
        var result = new byte[MergedMiningHeader.Length + 32 + sizeof(uint) + sizeof(uint)];
        var offset = 0;
        MergedMiningHeader.CopyTo(result, offset); offset += MergedMiningHeader.Length;
        CopyCoinbaseRoot(proof.Root, result, offset); offset += proof.Root.Length;
        // CLC2 chain ID 16 requires a collision-free 32-slot AuxPoW tree.
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 32); offset += sizeof(uint);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 0);
        return result;
    }

    public static byte[] BuildCoinbaseCommitment(string firstHash, int firstChainId,
        string secondHash, int secondChainId, string thirdHash, int thirdChainId,
        string fourthHash, int fourthChainId, string fifthHash, int fifthChainId,
        string sixthHash, int sixthChainId)
    {
        var proof = BuildChainProofs(firstHash, firstChainId, secondHash, secondChainId,
            thirdHash, thirdChainId, fourthHash, fourthChainId, fifthHash, fifthChainId,
            sixthHash, sixthChainId);
        var result = new byte[MergedMiningHeader.Length + 32 + sizeof(uint) + sizeof(uint)];
        var offset = 0;
        MergedMiningHeader.CopyTo(result, offset); offset += MergedMiningHeader.Length;
        CopyCoinbaseRoot(proof.Root, result, offset); offset += proof.Root.Length;
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 32); offset += sizeof(uint);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(offset, sizeof(uint)), 0);
        return result;
    }

    public static (byte[] Root, byte[][] FirstBranch, int FirstIndex,
        byte[][] SecondBranch, int SecondIndex, byte[][] ThirdBranch, int ThirdIndex,
        byte[][] FourthBranch, int FourthIndex, byte[][] FifthBranch, int FifthIndex)
        BuildChainProofs(string firstHash, int firstChainId, string secondHash, int secondChainId,
            string thirdHash, int thirdChainId, string fourthHash, int fourthChainId,
            string fifthHash, int fifthChainId)
    {
        var hashes = new[] { firstHash, secondHash, thirdHash, fourthHash, fifthHash };
        if(hashes.Any(hash => string.IsNullOrEmpty(hash) || hash.Length != 64))
            throw new ArgumentException("Auxiliary block hashes must contain exactly 32 bytes");
        var ids = new[] { firstChainId, secondChainId, thirdChainId, fourthChainId, fifthChainId };
        if(ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Auxiliary chains must have different chain IDs");
        const uint nonce = 0;
        const int height = 5;
        var indices = ids.Select(id => GetExpectedIndex(nonce, (uint) id, height)).ToArray();
        if(indices.Distinct().Count() != indices.Length)
            throw new InvalidOperationException("Auxiliary chain IDs collide in the 32-leaf AuxPoW tree");
        var leaves = Enumerable.Range(0, 32).Select(_ => new byte[32]).ToArray();
        for(var i = 0; i < hashes.Length; i++)
            leaves[indices[i]] = AuxiliaryHashToInternalBytes(hashes[i]);
        var levels = new List<byte[][]> { leaves };
        while(levels[^1].Length > 1)
        {
            var current = levels[^1];
            var next = new byte[current.Length / 2][];
            for(var i = 0; i < next.Length; i++)
                next[i] = DoubleSha256(current[i * 2].Concat(current[i * 2 + 1]).ToArray());
            levels.Add(next);
        }
        var root = levels[^1][0];
        byte[][] BranchFor(int index)
        {
            var branch = new byte[height][];
            for(var level = 0; level < height; level++)
                branch[level] = levels[level][(index >> level) ^ 1];
            return branch;
        }
        return (root,
            BranchFor(indices[0]), indices[0], BranchFor(indices[1]), indices[1],
            BranchFor(indices[2]), indices[2], BranchFor(indices[3]), indices[3],
            BranchFor(indices[4]), indices[4]);
    }

    public static (byte[] Root, byte[][] FirstBranch, int FirstIndex,
        byte[][] SecondBranch, int SecondIndex, byte[][] ThirdBranch, int ThirdIndex,
        byte[][] FourthBranch, int FourthIndex, byte[][] FifthBranch, int FifthIndex,
        byte[][] SixthBranch, int SixthIndex)
        BuildChainProofs(string firstHash, int firstChainId, string secondHash, int secondChainId,
            string thirdHash, int thirdChainId, string fourthHash, int fourthChainId,
            string fifthHash, int fifthChainId, string sixthHash, int sixthChainId)
    {
        var hashes = new[] { firstHash, secondHash, thirdHash, fourthHash, fifthHash, sixthHash };
        if(hashes.Any(hash => string.IsNullOrEmpty(hash) || hash.Length != 64))
            throw new ArgumentException("Auxiliary block hashes must contain exactly 32 bytes");
        var ids = new[] { firstChainId, secondChainId, thirdChainId, fourthChainId, fifthChainId, sixthChainId };
        if(ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Auxiliary chains must have different chain IDs");
        const uint nonce = 0;
        const int height = 5;
        var indices = ids.Select(id => GetExpectedIndex(nonce, (uint) id, height)).ToArray();
        if(indices.Distinct().Count() != indices.Length)
            throw new InvalidOperationException("Auxiliary chain IDs collide in the 32-leaf AuxPoW tree");
        var leaves = Enumerable.Range(0, 32).Select(_ => new byte[32]).ToArray();
        for(var i = 0; i < hashes.Length; i++)
            leaves[indices[i]] = AuxiliaryHashToInternalBytes(hashes[i]);
        var levels = new List<byte[][]> { leaves };
        while(levels[^1].Length > 1)
        {
            var current = levels[^1];
            var next = new byte[current.Length / 2][];
            for(var i = 0; i < next.Length; i++)
                next[i] = DoubleSha256(current[i * 2].Concat(current[i * 2 + 1]).ToArray());
            levels.Add(next);
        }
        var root = levels[^1][0];
        byte[][] BranchFor(int index)
        {
            var branch = new byte[height][];
            for(var level = 0; level < height; level++)
                branch[level] = levels[level][(index >> level) ^ 1];
            return branch;
        }
        return (root,
            BranchFor(indices[0]), indices[0], BranchFor(indices[1]), indices[1],
            BranchFor(indices[2]), indices[2], BranchFor(indices[3]), indices[3],
            BranchFor(indices[4]), indices[4], BranchFor(indices[5]), indices[5]);
    }

    private static byte[] AuxiliaryHashToInternalBytes(string hash)
    {
        var bytes = hash.HexToByteArray();
        Array.Reverse(bytes);
        return bytes;
    }

    private static void CopyCoinbaseRoot(byte[] internalRoot, byte[] destination, int offset)
    {
        // AuxPoW's uint256 merkle operations use serialized little-endian bytes.
        // Dogecoin-style validation reverses the computed root before matching the
        // merged-mining commitment in the parent coinbase script.
        for(var i = 0; i < internalRoot.Length; i++)
            destination[offset + i] = internalRoot[internalRoot.Length - 1 - i];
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

        // CMerkleTx::hashBlock. AuxPoW validation does not use this field, but
        // serialising the actual parent SHA256d hash is canonical.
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
