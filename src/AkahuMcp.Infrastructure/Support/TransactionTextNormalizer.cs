using System.Text;

namespace AkahuMcp.Infrastructure.Support;

internal static class TransactionTextNormalizer
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var previousWasSpace = false;

        foreach (var character in value.Trim().ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                previousWasSpace = false;
                continue;
            }

            if (!previousWasSpace)
            {
                builder.Append(' ');
                previousWasSpace = true;
            }
        }

        return builder.ToString().Trim();
    }

    public static string BuildSearchText(params string?[] values)
    {
        return string.Join(' ', values.Select(Normalize).Where(static value => !string.IsNullOrWhiteSpace(value)));
    }
}
