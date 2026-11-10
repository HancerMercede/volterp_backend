using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>
/// The seam that stages a journal entry without committing it. The reversal lives
/// here because the document that owns the transaction closes it.
/// </summary>
public class JournalEntryStagerServiceTests
{
    private static readonly Guid EntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da0");
    private static readonly Guid AssetAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da1");
    private static readonly Guid IncomeAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da2");

    private static JournalEntry EntryOfTheSale(JournalEntryStatus status = JournalEntryStatus.Posted)
    {
        var entry = new JournalEntry
        {
            Id = EntryId,
            CompanyId = Guid7TestValues.CompanyA,
            Code = "Ast-001",
            Description = "Sale Vent-001",
            Status = status,
            Source = JournalSource.Sale,
            SourceId = Guid7TestValues.SaleA,
            BusinessDate = new DateOnly(2026, 11, 7)
        };

        entry.Lines.Add(new JournalLine { AccountId = AssetAccountId, Debit = 100m });
        entry.Lines.Add(new JournalLine { AccountId = IncomeAccountId, Credit = 100m });
        return entry;
    }

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IJournalEntryRepository> JournalEntries,
        Mock<ICodeGeneratorService> Codes) BuildUnitOfWork()
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();

        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        mockCodes
            .Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Ast-002");

        mockJournalEntries
            .Setup(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry entry, CancellationToken _) => entry);

        return (mockUnitOfWork, mockJournalEntries, mockCodes);
    }

    private static JournalEntryStagerService BuildStager(Mock<IUnitOfWork> mockUnitOfWork,
        ICodeGeneratorService codes)
        => new(mockUnitOfWork.Object, codes);

    [Fact]
    public async Task StageReversalAsync_BuildsTheMirrorAndFlipsTheOriginal_WithoutCommitting()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockCodes) = BuildUnitOfWork();
        var entry = EntryOfTheSale();
        var stager = BuildStager(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await stager.StageReversalAsync(entry, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the mirror carries the swapped sides and the original is marked reversed
        result.Should().BeOfType<Either<Error, JournalEntry>.Right>();
        var mirror = ((Either<Error, JournalEntry>.Right)result).Value;
        mirror.ReversesEntryId.Should().Be(EntryId);
        mirror.Status.Should().Be(JournalEntryStatus.Posted);
        mirror.Lines.Should().HaveCount(2);
        mirror.Lines.Should().ContainSingle(line => line.Debit == 0m && line.Credit == 100m);
        mirror.Lines.Should().ContainSingle(line => line.Credit == 0m && line.Debit == 100m);

        entry.Status.Should().Be(JournalEntryStatus.Reversed);
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(mirror, It.IsAny<CancellationToken>()), Times.Once);
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(entry, It.IsAny<CancellationToken>()), Times.Once);

        // The document that owns the transaction closes it.
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StageReversalAsync_OfAnAlreadyReversedEntry_Refuses()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockCodes) = BuildUnitOfWork();
        var entry = EntryOfTheSale(JournalEntryStatus.Reversed);
        var stager = BuildStager(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await stager.StageReversalAsync(entry, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntry>.Left>();
        var error = ((Either<Error, JournalEntry>.Left)result).Value;
        error.Message.Should().Be("The entry was already reversed.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StageReversalAsync_WhenAMirrorAlreadyExists_Refuses()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockCodes) = BuildUnitOfWork();
        var entry = EntryOfTheSale();
        mockJournalEntries
            .Setup(j => j.ExistsSourceAsync(Guid7TestValues.CompanyA, JournalSource.Sale, EntryId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var stager = BuildStager(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await stager.StageReversalAsync(entry, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntry>.Left>();
        var error = ((Either<Error, JournalEntry>.Left)result).Value;
        error.Message.Should().Be("The entry was already reversed.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        entry.Status.Should().Be(JournalEntryStatus.Posted);
    }

    [Fact]
    public async Task StageReversalAsync_OfADraftEntry_Refuses()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockCodes) = BuildUnitOfWork();
        var entry = EntryOfTheSale(JournalEntryStatus.Draft);
        var stager = BuildStager(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await stager.StageReversalAsync(entry, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - only a posted entry reaches the ledger
        result.Should().BeOfType<Either<Error, JournalEntry>.Left>();
        var error = ((Either<Error, JournalEntry>.Left)result).Value;
        error.Message.Should().Be("Only a posted entry can be reversed.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
