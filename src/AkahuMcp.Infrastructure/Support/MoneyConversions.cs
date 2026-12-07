namespace AkahuMcp.Infrastructure.Support;

internal static class MoneyConversions
{
    public static long ToMinorUnits(decimal amount) => decimal.ToInt64(decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));

    public static decimal ToDecimal(long minorUnits) => minorUnits / 100m;

    public static decimal? ToDecimal(long? minorUnits) => minorUnits is null ? null : minorUnits.Value / 100m;
}
