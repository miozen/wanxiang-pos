using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PoC1.SqliteEfCore;

/// <summary>
/// 对齐 Java RoundingMode.HALF_UP 的业务计算舍入（AwayFromZero）。
/// </summary>
public static class PosMath
{
    public static decimal RoundHalfUp(decimal value, int decimals = 2)
        => Math.Round(value, decimals, MidpointRounding.AwayFromZero);

    public static long ToFixedInt(decimal value, int scale)
    {
        decimal factor = scale switch
        {
            2 => 100m,
            3 => 1000m,
            _ => throw new ArgumentOutOfRangeException(nameof(scale), $"Unsupported scale: {scale}")
        };

        decimal scaled = Math.Round(value * factor, 0, MidpointRounding.AwayFromZero);
        return checked((long)scaled);
    }

    public static decimal FromFixedInt(long raw, int scale)
    {
        decimal factor = scale switch
        {
            2 => 100m,
            3 => 1000m,
            _ => throw new ArgumentOutOfRangeException(nameof(scale), $"Unsupported scale: {scale}")
        };

        return raw / factor;
    }
}

/// <summary>
/// 按字段精度将 decimal 映射为 SQLite INTEGER 定点整数（不机械统一乘 100）。
/// </summary>
public sealed class DecimalToFixedIntConverter : ValueConverter<decimal, long>
{
    public DecimalToFixedIntConverter(int scale)
        : base(
            v => PosMath.ToFixedInt(v, scale),
            v => PosMath.FromFixedInt(v, scale))
    {
    }
}
