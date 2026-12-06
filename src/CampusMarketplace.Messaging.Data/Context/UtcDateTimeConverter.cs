using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CampusMarketplace.Messaging.Data.Context
{
    // SQL Server datetime2 does not store DateTimeKind, so values read back are marked as UTC here.
    public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
