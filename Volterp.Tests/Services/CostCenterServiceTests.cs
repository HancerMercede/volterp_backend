using System.Runtime.CompilerServices;
using EitherWay;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using Volterp.Application.DTOs.CostCenterDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>
/// The cost centre: the label a line of the journal may carry, the service that
/// owns it, the seam that validates it and the migration that creates it.
/// </summary>
public class CostCenterServiceTests
{
    private static readonly Guid CostCenterId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5dc1");
    private static readonly Guid EntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da0");
    private static readonly Guid AccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da1");
    private static readonly Guid IncomeAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5da2");

    private static CreateCostCenterRequest CreateRequest(
        string code = "CC-01",
        string name = "Sucursal norte",
        bool isActive = true,
        string? notes = null)
        => new(code, name, isActive, notes);

    private static UpdateCostCenterRequest UpdateRequest(
        string code = "CC-01",
        string name = "Sucursal norte",
        bool isActive = true,
        string? notes = null)
        => new(code, name, isActive, notes);

    private static CostCenter ExistingCostCenter(
        string code = "CC-01",
        string name = "Sucursal norte",
        bool isActive = true,
        Guid? companyId = null)
        => new()
        {
            Id = CostCenterId,
            CompanyId = companyId ?? Guid7TestValues.CompanyA,
            Code = code,
            Name = name,
            IsActive = isActive
        };

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<ICostCenterRepository> CostCenters) BuildUnitOfWork()
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockCostCenters = new Mock<ICostCenterRepository>();

        mockUnitOfWork.Setup(u => u.CostCenters).Returns(mockCostCenters.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return (mockUnitOfWork, mockCostCenters);
    }

    // ─────── The code is the accountant's own identifier ───────

    [Fact]
    public async Task CreateAsync_WithACodeAndAName_CreatesTheCostCentre()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();

        CostCenter? persisted = null;
        mockCostCenters
            .Setup(c => c.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockCostCenters
            .Setup(c => c.AddCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()))
            .Callback<CostCenter, CancellationToken>((costCenter, _) => persisted = costCenter)
            .ReturnsAsync((CostCenter costCenter, CancellationToken _) => costCenter);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Right>();
        var dto = ((Either<Error, CostCenterDto>.Right)result).Value;
        dto.Code.Should().Be("CC-01");
        dto.Name.Should().Be("Sucursal norte");
        dto.IsActive.Should().BeTrue();

        persisted.Should().NotBeNull();
        persisted!.CompanyId.Should().Be(Guid7TestValues.CompanyA,
            "the company comes from the token, never from the request.");
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithABlankCode_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "   "), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Left>();
        ((Either<Error, CostCenterDto>.Left)result).Value.Message.Should().Be("The code is required.");
        mockCostCenters.Verify(
            c => c.AddCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithoutAName_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(name: string.Empty), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Left>();
        ((Either<Error, CostCenterDto>.Left)result).Value.Message.Should().Be("The name is required.");
        mockCostCenters.Verify(
            c => c.AddCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithADuplicateCodeInTheSameCompany_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.ExistsCodeAsync(Guid7TestValues.CompanyA, "CC-01", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Left>();
        ((Either<Error, CostCenterDto>.Left)result).Value.Message.Should().Be("The code is already in use.");
        mockCostCenters.Verify(
            c => c.AddCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithACodeUsedInAnotherCompany_CreatesTheCostCentre()
    {
        // ARRANGE - the lookup of the code is scoped to the company of the caller.
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.ExistsCodeAsync(Guid7TestValues.CompanyA, "CC-01", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockCostCenters
            .Setup(c => c.AddCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CostCenter costCenter, CancellationToken _) => costCenter);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Right>();
        mockCostCenters.Verify(
            c => c.AddCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─────── The cost centre of the company ───────

    [Fact]
    public async Task UpdateAsync_ChangesTheCostCentreOfTheCompany()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter());
        mockCostCenters
            .Setup(c => c.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(CostCenterId,
            UpdateRequest(code: "CC-02", name: "Sucursal sur"), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Right>();
        var dto = ((Either<Error, CostCenterDto>.Right)result).Value;
        dto.Code.Should().Be("CC-02");
        dto.Name.Should().Be("Sucursal sur");
        mockCostCenters.Verify(
            c => c.UpdateCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_OfAnotherCompany_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter(companyId: Guid7TestValues.CompanyB));

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(CostCenterId, UpdateRequest(),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Left>();
        ((Either<Error, CostCenterDto>.Left)result).Value.Message.Should().Be("The cost centre was not found.");
        mockCostCenters.Verify(
            c => c.UpdateCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithTheCodeOfAnotherCostCentre_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter());
        mockCostCenters
            .Setup(c => c.ExistsCodeAsync(Guid7TestValues.CompanyA, "CC-02", CostCenterId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(CostCenterId, UpdateRequest(code: "CC-02"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Left>();
        ((Either<Error, CostCenterDto>.Left)result).Value.Message.Should().Be("The code is already in use.");
        mockCostCenters.Verify(
            c => c.UpdateCostCenterAsync(It.IsAny<CostCenter>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ClosesTheCostCentreAndKeepsItsHistory()
    {
        // ARRANGE - a closed cost centre takes no new postings and keeps its history.
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter());
        mockCostCenters
            .Setup(c => c.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(CostCenterId, UpdateRequest(isActive: false),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CostCenterDto>.Right>();
        ((Either<Error, CostCenterDto>.Right)result).Value.IsActive.Should().BeFalse();
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─────── The cost centre with history cannot be deleted ───────

    [Fact]
    public async Task DeleteAsync_OfACostCentreWithJournalLines_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter());
        mockCostCenters
            .Setup(c => c.HasJournalLinesAsync(Guid7TestValues.CompanyA, CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(CostCenterId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        ((Either<Error, Unit>.Left)result).Value.Message
            .Should().Be("The cost centre cannot be deleted because it has journal entries.");
        mockCostCenters.Verify(
            c => c.DeleteCostCenterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_OfACostCentreWithoutJournalLines_DeletesIt()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter());
        mockCostCenters
            .Setup(c => c.HasJournalLinesAsync(Guid7TestValues.CompanyA, CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(CostCenterId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Right>();
        mockCostCenters.Verify(
            c => c.DeleteCostCenterAsync(CostCenterId, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_OfAnotherCompany_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter(companyId: Guid7TestValues.CompanyB));

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(CostCenterId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        ((Either<Error, Unit>.Left)result).Value.Message.Should().Be("The cost centre was not found.");
        mockCostCenters.Verify(
            c => c.DeleteCostCenterAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsTheCostCentersOfTheCompany()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters) = BuildUnitOfWork();
        mockCostCenters
            .Setup(c => c.GetAllAsync(Guid7TestValues.CompanyA, It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<CostCenter>
            {
                RowCount = 1,
                PageNumber = 1,
                PageSize = 10,
                PageCount = 1,
                Items = [ExistingCostCenter()]
            });

        var service = new CostCenterService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetAllAsync(1, 10, Guid7TestValues.CompanyA);

        // ASSERT
        result.Items.Should().HaveCount(1);
        result.Items[0].Id.Should().Be(CostCenterId);
        result.Items[0].Code.Should().Be("CC-01");
    }

    // ─────── The seam: the line that carries a cost centre ───────

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<ICostCenterRepository> CostCenters,
        Mock<ICodeGeneratorService> Codes) BuildSeam()
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockCostCenters = new Mock<ICostCenterRepository>();
        var mockAccounts = new Mock<IAccountRepository>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();

        mockUnitOfWork.Setup(u => u.CostCenters).Returns(mockCostCenters.Object);
        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);
        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        mockUnitOfWork
            .Setup(u => u.IsDateInClosedPeriodAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        mockAccounts
            .Setup(a => a.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => new Account
            {
                Id = id,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101",
                IsPostable = true,
                IsActive = true
            });

        mockJournalEntries
            .Setup(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry entry, CancellationToken _) => entry);

        mockCodes
            .Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Ast-002");

        return (mockUnitOfWork, mockCostCenters, mockCodes);
    }

    private static JournalEntry EntryWith(Guid? costCenterId)
    {
        var entry = new JournalEntry
        {
            Id = EntryId,
            CompanyId = Guid7TestValues.CompanyA,
            Code = "Ast-001",
            Description = "Venta de mercaderia",
            Status = JournalEntryStatus.Posted,
            Source = JournalSource.Manual,
            BusinessDate = new DateOnly(2026, 12, 3)
        };

        entry.Lines.Add(new JournalLine { AccountId = AccountId, Debit = 100m, CostCenterId = costCenterId });
        entry.Lines.Add(new JournalLine { AccountId = IncomeAccountId, Credit = 100m, CostCenterId = costCenterId });
        return entry;
    }

    [Fact]
    public async Task ValidateAsync_OfALineWithACostCentreOfAnotherCompany_Refuses()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters, mockCodes) = BuildSeam();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter(companyId: Guid7TestValues.CompanyB));

        var stager = new JournalEntryStagerService(mockUnitOfWork.Object, mockCodes.Object);

        // ACT
        var error = await stager.ValidateAsync(EntryWith(CostCenterId), Guid7TestValues.CompanyA);

        // ASSERT
        error.Should().NotBeNull();
        error!.Message.Should().Be("One of the cost centres of the entry does not exist in this company.");
    }

    [Fact]
    public async Task ValidateAsync_OfALineWithAClosedCostCentre_Refuses()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters, mockCodes) = BuildSeam();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter(isActive: false));

        var stager = new JournalEntryStagerService(mockUnitOfWork.Object, mockCodes.Object);

        // ACT
        var error = await stager.ValidateAsync(EntryWith(CostCenterId), Guid7TestValues.CompanyA);

        // ASSERT
        error.Should().NotBeNull();
        error!.Message.Should().Be("The cost centre CC-01 is not active.");
    }

    [Fact]
    public async Task ValidateAsync_OfALineWithAnActiveCostCentreOfTheCompany_Passes()
    {
        // ARRANGE
        var (mockUnitOfWork, mockCostCenters, mockCodes) = BuildSeam();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter());

        var stager = new JournalEntryStagerService(mockUnitOfWork.Object, mockCodes.Object);

        // ACT
        var error = await stager.ValidateAsync(EntryWith(CostCenterId), Guid7TestValues.CompanyA);

        // ASSERT
        error.Should().BeNull();
    }

    [Fact]
    public async Task ValidateAsync_OfALineWithoutACostCentre_Passes()
    {
        // ARRANGE - the cost centre of a line is optional.
        var (mockUnitOfWork, mockCostCenters, mockCodes) = BuildSeam();
        var stager = new JournalEntryStagerService(mockUnitOfWork.Object, mockCodes.Object);

        // ACT
        var error = await stager.ValidateAsync(EntryWith(null), Guid7TestValues.CompanyA);

        // ASSERT
        error.Should().BeNull();
        mockCostCenters.Verify(
            c => c.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task StageReversalAsync_OfAnEntryWhoseCostCentreWasClosedAfterwards_Succeeds()
    {
        // ARRANGE - the cost centre was closed after the entry was posted.
        var (mockUnitOfWork, mockCostCenters, mockCodes) = BuildSeam();
        mockCostCenters
            .Setup(c => c.GetByIdAsync(CostCenterId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingCostCenter(isActive: false));

        var stager = new JournalEntryStagerService(mockUnitOfWork.Object, mockCodes.Object);

        // ACT
        var result = await stager.StageReversalAsync(EntryWith(CostCenterId), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA);

        // ASSERT - a correction is not a posting: the closed cost centre does not block it.
        result.Should().BeOfType<Either<Error, JournalEntry>.Right>();
        var mirror = ((Either<Error, JournalEntry>.Right)result).Value;
        mirror.Lines.Should().OnlyContain(line => line.CostCenterId == CostCenterId);
        mockCostCenters.Verify(
            c => c.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── The migration ───────

    [Fact]
    public void Migration_CreatesTheCostCentreTableAndTheColumnOfTheLine()
    {
        // ASSERT
        var migration = File.ReadAllText(MigrationPath());

        migration.Should().Contain("name: \"CostCenters\"");
        migration.Should().Contain("name: \"CostCenterId\"");
        migration.Should().Contain("IX_CostCenters_CompanyId_Code");
        migration.Should().Contain("FK_JournalLines_CostCenters_CostCenterId");
        migration.Should().Contain("onDelete: ReferentialAction.Restrict");
    }

    [Fact]
    public void Model_CarriesTheCostCentreTableAndTheOptionalColumnOfTheLine()
    {
        // ASSERT - building the model also proves the tenant scope: the guard fails the build without it.
        using var db = new VolterpDbContext(SqliteOptions());

        var costCenter = db.Model.FindEntityType(typeof(CostCenter))!;

        costCenter.GetIndexes().Should().Contain(index =>
            index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(new[] { "CompanyId", "Code" }));

        var line = db.Model.FindEntityType(typeof(JournalLine))!;

        line.FindProperty("CostCenterId")!.IsNullable.Should().BeTrue();
        var costCenterForeignKey = line.GetForeignKeys()
            .Single(fk => fk.PrincipalEntityType.ClrType == typeof(CostCenter));
        costCenterForeignKey.DeleteBehavior.Should().Be(DeleteBehavior.Restrict,
            "the cost centre of a line cannot disappear: the guard answers before the delete reaches the database.");
    }

    private static DbContextOptions<VolterpDbContext> SqliteOptions()
        => new DbContextOptionsBuilder<VolterpDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

    private static string MigrationPath()
    {
        var fromSource = Path.Combine(SourceDirectory(), "..", "..", "Volterp.Infrastructure", "Migrations");
        var found = FindMigration(fromSource);

        if (found is not null)
            return found;

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);

            while (directory is not null)
            {
                found = FindMigration(Path.Combine(directory.FullName, "Volterp.Infrastructure", "Migrations"));

                if (found is not null)
                    return found;

                directory = directory.Parent;
            }
        }

        throw new InvalidOperationException("The cost centre migration was not found next to the test sources.");
    }

    private static string? FindMigration(string migrationsDirectory)
    {
        if (!Directory.Exists(migrationsDirectory))
            return null;

        return Directory.GetFiles(migrationsDirectory, "*.cs")
            .Where(file => !file.EndsWith(".Designer.cs"))
            .Where(file => Path.GetFileName(file).EndsWith("AddCostCenters.cs"))
            .SingleOrDefault();
    }

    private static string SourceDirectory([CallerFilePath] string sourceFile = "")
        => Path.GetDirectoryName(sourceFile)!;
}
