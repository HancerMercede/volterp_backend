using System.Reflection;
using EitherWay;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Volterp.Api.Controllers;
using Volterp.Application.Abstractions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class DgiiReportsControllerTests
{
    // The byte order mark the Office Virtual rejects at the start of a file.
    private static readonly byte[] ByteOrderMark = [0xEF, 0xBB, 0xBF];

    private sealed class FixedTenantContext(Guid? companyId) : ITenantContext
    {
        public Guid? CompanyId => companyId;

        public bool IsUnrestricted => false;
    }

    private static MethodInfo[] Actions() => typeof(DgiiReportsController)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void DgiiReportsController_RequiresAuthentication_AndAllowsNoAnonymousAction()
    {
        // ASSERT
        var authorizeAttribute = typeof(DgiiReportsController)
            .GetCustomAttribute<AuthorizeAttribute>(inherit: true);

        authorizeAttribute.Should().NotBeNull(
            "DgiiReportsController must require authentication at the class level, matching the sibling controllers.");

        var anonymousActions = Actions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(m => m.Name)
            .ToArray();

        anonymousActions.Should().BeEmpty(
            "no public action on DgiiReportsController may opt out of the class-level [Authorize] requirement");
    }

    [Fact]
    public void DgiiReportsController_IsMappedToTheApiDgiiReportsRoute()
    {
        // ASSERT
        var route = typeof(DgiiReportsController).GetCustomAttribute<RouteAttribute>();

        route.Should().NotBeNull();
        route!.Template.Should().Be("api/dgii-reports");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSales607RowsAsAReadOverAMonth()
    {
        // ASSERT
        var rows = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSales607Rows));

        rows.Should().NotBeNull();
        rows!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("sales-607");
        rows.GetParameters().Should().Contain(p => p.Name == "year");
        rows.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSales607FileAsADownload()
    {
        // ASSERT
        var file = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSales607Text));

        file.Should().NotBeNull();
        file!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("sales-607.txt");
        file.GetParameters().Should().Contain(p => p.Name == "year");
        file.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSales608FileAsADownload()
    {
        // ASSERT
        var file = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSales608Text));

        file.Should().NotBeNull();
        file!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("sales-608.txt");
        file.GetParameters().Should().Contain(p => p.Name == "year");
        file.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSales606FileAsADownload()
    {
        // ASSERT
        var file = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSales606Text));

        file.Should().NotBeNull();
        file!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("sales-606.txt");
        file.GetParameters().Should().Contain(p => p.Name == "year");
        file.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSales608RowsAsAReadOverAMonth()
    {
        // ASSERT
        var rows = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSales608Rows));

        rows.Should().NotBeNull();
        rows!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("sales-608");
        rows.GetParameters().Should().Contain(p => p.Name == "year");
        rows.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSales606RowsAsAReadOverAMonth()
    {
        // ASSERT
        var rows = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSales606Rows));

        rows.Should().NotBeNull();
        rows!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("sales-606");
        rows.GetParameters().Should().Contain(p => p.Name == "year");
        rows.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesTheSummaryOfThePeriod()
    {
        // ASSERT
        var summary = Actions().SingleOrDefault(m => m.Name == nameof(DgiiReportsController.GetSummary));

        summary.Should().NotBeNull();
        summary!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("summary");
        summary.GetParameters().Should().Contain(p => p.Name == "year");
        summary.GetParameters().Should().Contain(p => p.Name == "month");
    }

    [Fact]
    public void DgiiReportsController_ExposesNoWriteAction()
    {
        // ASSERT — a report reads the sales; it never writes them.
        var writeActions = Actions()
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null
                        || m.GetCustomAttribute<HttpPutAttribute>() is not null
                        || m.GetCustomAttribute<HttpDeleteAttribute>() is not null)
            .ToArray();

        writeActions.Should().BeEmpty();
    }

    [Fact]
    public async Task DgiiReportsController_ReturnsTheFileOfTheMonthWithoutTheByteOrderMark()
    {
        // ARRANGE
        var mockReports = new Mock<IDgiiReportService>();
        mockReports
            .Setup(r => r.GetSales607TextAsync(2026, 11, Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, Sales607TextDto>.ToRight(
                new Sales607TextDto("DGII_F_607_101234563_202611.TXT", "101234563|202611|1\r\n101234563|1|B0100000001")));

        var mockServiceManager = new Mock<IServiceManager>();
        mockServiceManager.Setup(m => m.DgiiReports).Returns(mockReports.Object);

        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(Guid7TestValues.CompanyA));
        httpContext.RequestServices = services.BuildServiceProvider();

        var controller = new DgiiReportsController(mockServiceManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        // ACT
        var action = await controller.GetSales607Text(2026, 11, CancellationToken.None);

        // ASSERT
        var file = action.Should().BeOfType<FileContentResult>().Subject;
        file.FileContents.Should().NotBeEmpty("the controller returns the file of the month.");
        file.FileContents.Take(ByteOrderMark.Length).Should().NotEqual(ByteOrderMark,
            "the Office Virtual rejects a file that starts with the byte order mark.");
    }

    [Fact]
    public async Task DgiiReportsController_ReturnsTheFileOfThePurchasesWithoutTheByteOrderMark()
    {
        // ARRANGE
        var mockReports = new Mock<IDgiiReportService>();
        mockReports
            .Setup(r => r.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, Sales606TextDto>.ToRight(
                new Sales606TextDto("DGII_F_606_101234563_202611.TXT", "101234563|202611|1\r\n130862346|1|09|B0100000001")));

        var mockServiceManager = new Mock<IServiceManager>();
        mockServiceManager.Setup(m => m.DgiiReports).Returns(mockReports.Object);

        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(Guid7TestValues.CompanyA));
        httpContext.RequestServices = services.BuildServiceProvider();

        var controller = new DgiiReportsController(mockServiceManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        // ACT
        var action = await controller.GetSales606Text(2026, 11, CancellationToken.None);

        // ASSERT
        var file = action.Should().BeOfType<FileContentResult>().Subject;
        file.FileContents.Should().NotBeEmpty("the controller returns the file of the month.");
        file.FileContents.Take(ByteOrderMark.Length).Should().NotEqual(ByteOrderMark,
            "the Office Virtual rejects a file that starts with the byte order mark.");
    }

    // The name of the file is what the Office Virtual expects: the format,
    // the taxpayer and the period travel in it.
    [Fact]
    public async Task DgiiReportsController_NamesTheFileOfThePurchasesTheWayTheOfficeVirtualExpects()
    {
        // ARRANGE
        var mockReports = new Mock<IDgiiReportService>();
        mockReports
            .Setup(r => r.GetSales606TextAsync(2026, 11, Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, Sales606TextDto>.ToRight(
                new Sales606TextDto("DGII_F_606_101234563_202611.TXT", "101234563|202611|1\r\n130862346|1|09|B0100000001")));

        var mockServiceManager = new Mock<IServiceManager>();
        mockServiceManager.Setup(m => m.DgiiReports).Returns(mockReports.Object);

        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(Guid7TestValues.CompanyA));
        httpContext.RequestServices = services.BuildServiceProvider();

        var controller = new DgiiReportsController(mockServiceManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        // ACT
        var action = await controller.GetSales606Text(2026, 11, CancellationToken.None);

        // ASSERT
        var file = action.Should().BeOfType<FileContentResult>().Subject;
        file.FileDownloadName.Should().Be("DGII_F_606_101234563_202611.TXT",
            "the Office Virtual expects the file of the purchases with that name.");
    }

    [Fact]
    public async Task DgiiReportsController_AnswersTheRowsOfTheAnnulledDocumentsOfThePeriod()
    {
        // ARRANGE
        var mockReports = new Mock<IDgiiReportService>();
        mockReports
            .Setup(r => r.GetSales608RowsAsync(2026, 11, Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, IReadOnlyList<Sales608RowDto>>.ToRight(
                [new Sales608RowDto("B0100000048", new DateOnly(2026, 11, 15), "06")]));

        var mockServiceManager = new Mock<IServiceManager>();
        mockServiceManager.Setup(m => m.DgiiReports).Returns(mockReports.Object);

        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(Guid7TestValues.CompanyA));
        httpContext.RequestServices = services.BuildServiceProvider();

        var controller = new DgiiReportsController(mockServiceManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        // ACT
        var action = await controller.GetSales608Rows(2026, 11, CancellationToken.None);

        // ASSERT
        var rows = action.Result.Should().BeOfType<OkObjectResult>().Subject.Value
            .Should().BeAssignableTo<IReadOnlyList<Sales608RowDto>>().Subject;
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0100000048");
    }

    [Fact]
    public async Task DgiiReportsController_AnswersTheRowsOfThePurchasesOfThePeriod()
    {
        // ARRANGE
        var mockReports = new Mock<IDgiiReportService>();
        mockReports
            .Setup(r => r.GetSales606RowsAsync(2026, 11, Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, IReadOnlyList<Sales606RowDto>>.ToRight(
                [
                    new Sales606RowDto(
                        SupplierIdentification: "130862346",
                        IdentificationType: "1",
                        PurchaseKind: "09",
                        DocumentNumber: "B0100000001",
                        ModifiedDocumentNumber: null,
                        DocumentDate: new DateOnly(2026, 11, 15),
                        PaymentDate: null,
                        ServicesAmount: 0m,
                        GoodsAmount: 1000m,
                        TotalAmount: 1000m,
                        ItbisInvoiced: 180m,
                        ItbisWithheld: null,
                        ItbisSubjectToProportionality: null,
                        ItbisTakenToCost: null,
                        ItbisToAdvance: null,
                        ItbisPerceivedInPurchases: null,
                        IncomeTaxWithholdingType: null,
                        IncomeTaxWithheldAmount: null,
                        IsrPerceivedInPurchases: null,
                        SelectiveConsumptionTax: null,
                        OtherTaxes: null,
                        LegalTipAmount: null,
                        PaymentMethod: "1")
                ]));

        var mockServiceManager = new Mock<IServiceManager>();
        mockServiceManager.Setup(m => m.DgiiReports).Returns(mockReports.Object);

        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(Guid7TestValues.CompanyA));
        httpContext.RequestServices = services.BuildServiceProvider();

        var controller = new DgiiReportsController(mockServiceManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        // ACT
        var action = await controller.GetSales606Rows(2026, 11, CancellationToken.None);

        // ASSERT
        var rows = action.Result.Should().BeOfType<OkObjectResult>().Subject.Value
            .Should().BeAssignableTo<IReadOnlyList<Sales606RowDto>>().Subject;
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0100000001");
    }

    [Fact]
    public async Task DgiiReportsController_AnswersTheSummaryOfThePeriod()
    {
        // ARRANGE
        var mockReports = new Mock<IDgiiReportService>();
        mockReports
            .Setup(r => r.GetPeriodSummaryAsync(2026, 11, Guid7TestValues.CompanyA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, DgiiPeriodSummaryDto>.ToRight(
                new DgiiPeriodSummaryDto(
                    "101234563",
                    2026,
                    11,
                    [
                        new DgiiFormatFileDto("607", 1, "DGII_F_607_101234563_202611.TXT"),
                        new DgiiFormatFileDto("608", 0, "DGII_F_608_101234563_202611.TXT"),
                        new DgiiFormatFileDto("606", 2, "DGII_F_606_101234563_202611.TXT")
                    ],
                    new DgiiPeriodMissingDto([], []))));

        var mockServiceManager = new Mock<IServiceManager>();
        mockServiceManager.Setup(m => m.DgiiReports).Returns(mockReports.Object);

        var httpContext = new DefaultHttpContext();
        var services = new ServiceCollection();
        services.AddSingleton<ITenantContext>(new FixedTenantContext(Guid7TestValues.CompanyA));
        httpContext.RequestServices = services.BuildServiceProvider();

        var controller = new DgiiReportsController(mockServiceManager.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        // ACT
        var action = await controller.GetSummary(2026, 11, CancellationToken.None);

        // ASSERT
        var summary = action.Result.Should().BeOfType<OkObjectResult>().Subject.Value
            .Should().BeOfType<DgiiPeriodSummaryDto>().Subject;
        summary.TaxpayerRnc.Should().Be("101234563");
        summary.Formats.Should().HaveCount(3);
        summary.Formats[2].RecordCount.Should().Be(2);
    }
}
