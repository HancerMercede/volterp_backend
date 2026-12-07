using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volterp.Api.Controllers;
using Xunit;

namespace Volterp.Tests.Services;

public class DgiiReportsControllerTests
{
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
}
