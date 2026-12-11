using System.Numerics;
using Miningcore.Configuration;

namespace Miningcore.Blockchain.Equihash;

public static class EquihashUtils
{
    private const int TargetBits = EquihashConstants.TargetPaddingLength * 8;
    private static readonly BigInteger MaxTarget = (BigInteger.One << TargetBits) - 1;

    public static string EncodeTarget(double difficulty, EquihashCoinTemplate.EquihashNetworkParams chainConfig)
    {
        if(!double.IsFinite(difficulty) || difficulty <= 0)
            throw new ArgumentOutOfRangeException(nameof(difficulty));

        // Divide by the exact binary value of the assigned difficulty before rounding the target.
        var exponent = Math.ILogB(difficulty) - 52;
        var significand = new BigInteger(Math.ScaleB(difficulty, -exponent));
        var diff1 = new BigInteger(chainConfig.Diff1Value.ToByteArrayUnsigned(), isUnsigned: true, isBigEndian: true);
        var target = exponent < 0 ? (diff1 << -exponent) / significand : diff1 / (significand << exponent);
        var bytes = BigInteger.Min(target, MaxTarget).ToByteArray(isUnsigned: true, isBigEndian: true);
        return Convert.ToHexStringLower(bytes).PadLeft(TargetBits / 4, '0');
    }
}
