using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Volterp.Infrastructure.Data;
using Xunit;

namespace Volterp.Tests.Infrastructure;

// Every instant of the model is written to a 'timestamp with time zone'
// column, and Npgsql only accepts a DateTime with Kind=Utc there. The
// converter of the model is what makes that true of every property,
// including the ones that nobody thought about.
//
// This probe walks the model: it needs no database, and it fails the moment
// somebody adds a date property that escapes the converter.
public class UtcDateTimeConverterModelTests
{
    private const string ConnectionString =
        "Host=localhost;Database=volterp;Username=volterp;Password=temppassword123;Port=5432";

    [Fact]
    public void EveryInstantOfTheModelIsConvertedToUtc()
    {
        using var context = Context();

        var instants = 0;

        foreach (var entityType in context.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType != typeof(DateTime) && property.ClrType != typeof(DateTime?))
                    continue;

                instants++;

                var converter = property.GetValueConverter();

                converter.Should().NotBeNull(
                    $"{entityType.DisplayName()}.{property.Name} goes to a 'timestamp with time zone' column, and Npgsql only writes a date with Kind=Utc there");

                if (property.ClrType == typeof(DateTime))
                {
                    var typed = (ValueConverter<DateTime, DateTime>)converter!;
                    var toProvider = typed.ConvertToProviderExpression.Compile();
                    var fromProvider = typed.ConvertFromProviderExpression.Compile();

                    var unspecified = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Unspecified);
                    var utc = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);

                    toProvider(unspecified).Should().Be(utc,
                        "the date is re-tagged, the clock does not move");
                    toProvider(utc).Should().Be(utc,
                        "a date that is already UTC keeps its value");
                    fromProvider(utc).Should().Be(utc,
                        "the date that comes back from the database is UTC");
                }
                else
                {
                    var typed = (ValueConverter<DateTime?, DateTime?>)converter!;
                    var toProvider = typed.ConvertToProviderExpression.Compile();
                    var fromProvider = typed.ConvertFromProviderExpression.Compile();

                    var unspecified = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Unspecified);
                    var utc = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);

                    toProvider(unspecified).Should().Be(utc,
                        "the date is re-tagged, the clock does not move");
                    toProvider(utc).Should().Be(utc,
                        "a date that is already UTC keeps its value");
                    toProvider(null).Should().BeNull("an empty date stays empty");
                    fromProvider(utc).Should().Be(utc,
                        "the date that comes back from the database is UTC");
                }
            }
        }

        instants.Should().BeGreaterThan(0, "the model has dates");
    }

    [Fact]
    public void TheDaysOfTheModelAreLeftAlone()
    {
        using var context = Context();

        var days = 0;

        foreach (var entityType in context.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType != typeof(DateOnly) && property.ClrType != typeof(DateOnly?))
                    continue;

                days++;

                property.GetValueConverter().Should().BeNull(
                    $"{entityType.DisplayName()}.{property.Name} goes to a 'date' column: a DateOnly has no kind, and a converter of instants would not know what to do with it");
            }
        }

        days.Should().BeGreaterThan(0, "the model has days");
    }

    private static VolterpDbContext Context()
    {
        var options = new DbContextOptionsBuilder<VolterpDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new VolterpDbContext(options);
    }
}
