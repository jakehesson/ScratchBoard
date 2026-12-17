using System.Globalization;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ScratchBoard.ResourceAccess.Persistence;

internal sealed class UtcIso8601DateTimeOffsetConverter : ValueConverter<DateTimeOffset, string>
{
    private const string Iso8601UtcFormat = "yyyy-MM-ddTHH:mm:ss.fffffffZ";

    public UtcIso8601DateTimeOffsetConverter()
        : base(
            v => ToIso8601Utc(v),
            s => FromIso8601Utc(s))
    {
    }

    internal static string ToIso8601Utc(DateTimeOffset value) =>
        value.ToUniversalTime().ToString(Iso8601UtcFormat, CultureInfo.InvariantCulture);

    internal static DateTimeOffset FromIso8601Utc(string value) =>
        DateTimeOffset.Parse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}

internal sealed class NullableUtcIso8601DateTimeOffsetConverter : ValueConverter<DateTimeOffset?, string?>
{
    public NullableUtcIso8601DateTimeOffsetConverter()
        : base(
            v => v.HasValue ? UtcIso8601DateTimeOffsetConverter.ToIso8601Utc(v.Value) : null,
            s => s != null ? UtcIso8601DateTimeOffsetConverter.FromIso8601Utc(s) : null)
    {
    }
}
