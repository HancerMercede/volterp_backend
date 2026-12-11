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

    // The number of instants the model has today: the verifier counted them
    // against the snapshot of the migrations. The count is what says that a
    // new property is covered by the converter: a property that appears has
    // to say so here.
    private const int ExpectedInstants = 76;

    // The number of days the model has today.
    private const int ExpectedDays = 9;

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

                property.GetColumnType().Should().Be("timestamp with time zone",
                    $"{entityType.DisplayName()}.{property.Name} is an instant: it goes to a 'timestamp with time zone' column");

                if (property.ClrType == typeof(DateTime))
                {
                    var typed = (ValueConverter<DateTime, DateTime>)converter!;
                    var toProvider = typed.ConvertToProviderExpression.Compile();
                    var fromProvider = typed.ConvertFromProviderExpression.Compile();

                    var unspecified = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Unspecified);
                    var utc = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);

                    // The local time of another zone: the same instant read in
                    // a clock that is not the machine's. A DateTime with
                    // Kind=Local carries no offset of its own, so the wall
                    // clock of that other zone is built here.
                    var local = LocalOfAnotherZone(utc);

                    // The ticks are what say that the clock does not move, and
                    // the kind is what says that Npgsql accepts the date.
                    toProvider(unspecified).Ticks.Should().Be(unspecified.Ticks,
                        "the date is re-tagged, the clock does not move");
                    toProvider(unspecified).Kind.Should().Be(DateTimeKind.Utc,
                        "the date that reaches the database is UTC");
                    toProvider(utc).Ticks.Should().Be(utc.Ticks,
                        "a date that is already UTC keeps its value");
                    toProvider(utc).Kind.Should().Be(DateTimeKind.Utc,
                        "a date that is already UTC stays UTC");
                    toProvider(local).Ticks.Should().Be(local.Ticks,
                        "the date that arrives as the local time of another zone is re-tagged, the clock does not move");
                    toProvider(local).Kind.Should().Be(DateTimeKind.Utc,
                        "the date that reaches the database is UTC, whatever the kind it arrived with");
                    fromProvider(utc).Ticks.Should().Be(utc.Ticks,
                        "the date that comes back from the database is the one that went in");
                    fromProvider(utc).Kind.Should().Be(DateTimeKind.Utc,
                        "the date that comes back from the database is UTC");
                }
                else
                {
                    var typed = (ValueConverter<DateTime?, DateTime?>)converter!;
                    var toProvider = typed.ConvertToProviderExpression.Compile();
                    var fromProvider = typed.ConvertFromProviderExpression.Compile();

                    var unspecified = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Unspecified);
                    var utc = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);
                    var local = LocalOfAnotherZone(utc);

                    toProvider(unspecified).Should().NotBeNull();
                    toProvider(unspecified)!.Value.Ticks.Should().Be(unspecified.Ticks,
                        "the date is re-tagged, the clock does not move");
                    toProvider(unspecified)!.Value.Kind.Should().Be(DateTimeKind.Utc,
                        "the date that reaches the database is UTC");
                    toProvider(utc).Should().NotBeNull();
                    toProvider(utc)!.Value.Ticks.Should().Be(utc.Ticks,
                        "a date that is already UTC keeps its value");
                    toProvider(utc)!.Value.Kind.Should().Be(DateTimeKind.Utc,
                        "a date that is already UTC stays UTC");
                    toProvider(local).Should().NotBeNull();
                    toProvider(local)!.Value.Ticks.Should().Be(local.Ticks,
                        "the date that arrives as the local time of another zone is re-tagged, the clock does not move");
                    toProvider(local)!.Value.Kind.Should().Be(DateTimeKind.Utc,
                        "the date that reaches the database is UTC, whatever the kind it arrived with");
                    toProvider(null).Should().BeNull("an empty date stays empty");
                    fromProvider(utc).Should().NotBeNull();
                    fromProvider(utc)!.Value.Ticks.Should().Be(utc.Ticks,
                        "the date that comes back from the database is the one that went in");
                    fromProvider(utc)!.Value.Kind.Should().Be(DateTimeKind.Utc,
                        "the date that comes back from the database is UTC");
                }
            }
        }

        instants.Should().Be(ExpectedInstants,
            "the model has {0} instants today: a new one has to say so here", ExpectedInstants);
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

                property.GetColumnType().Should().Be("date",
                    $"{entityType.DisplayName()}.{property.Name} is a day: it goes to a 'date' column");
            }
        }

        days.Should().Be(ExpectedDays,
            "the model has {0} days today: a new one has to say so here", ExpectedDays);
    }

    // The wall clock of a zone that is not the machine's: the same instant,
    // read five hours away from the clock of the machine. A DateTime with
    // Kind=Local carries no offset of its own, so the wall clock of that
    // other zone is what is built here.
    private static DateTime LocalOfAnotherZone(DateTime instant)
    {
        var machine = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now);
        var other = machine + TimeSpan.FromHours(5);

        return DateTime.SpecifyKind(instant + other, DateTimeKind.Local);
    }

    private static VolterpDbContext Context()
    {
        var options = new DbContextOptionsBuilder<VolterpDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new VolterpDbContext(options);
    }
}
