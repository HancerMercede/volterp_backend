using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volterp.Api.Controllers;
using Xunit;

namespace Volterp.Tests.Services;

public class AccountingReportsControllerTests
{
    private static MethodInfo[] Actions() => typeof(AccountingReportsController)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void AccountingReportsController_RequiresAuthentication_AndAllowsNoAnonymousAction()
    {
        // ASSERT
        var authorizeAttribute = typeof(AccountingReportsController)
            .GetCustomAttribute<AuthorizeAttribute>(inherit: true);

        authorizeAttribute.Should().NotBeNull(
            "AccountingReportsController must require authentication at the class level, matching the sibling controllers.");

        var anonymousActions = Actions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(m => m.Name)
            .ToArray();

        anonymousActions.Should().BeEmpty(
            "no public action on AccountingReportsController may opt out of the class-level [Authorize] requirement");
    }

    [Fact]
    public void AccountingReportsController_IsMappedToTheApiAccountingReportsRoute()
    {
        // ASSERT
        var route = typeof(AccountingReportsController).GetCustomAttribute<RouteAttribute>();

        route.Should().NotBeNull();
        route!.Template.Should().Be("api/accounting-reports");
    }

    [Fact]
    public void AccountingReportsController_ExposesTheBalanceAsAReadOverAPeriod()
    {
        // ASSERT
        var balance = Actions().SingleOrDefault(m => m.Name == nameof(AccountingReportsController.GetBalance));

        balance.Should().NotBeNull();
        balance!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("balance");
        balance.GetParameters().Should().Contain(p => p.Name == "from");
        balance.GetParameters().Should().Contain(p => p.Name == "to");
    }

    [Fact]
    public void AccountingReportsController_ExposesTheIncomeStatementAsAReadOverAPeriod()
    {
        // ASSERT
        var incomeStatement = Actions().SingleOrDefault(m => m.Name == nameof(AccountingReportsController.GetIncomeStatement));

        incomeStatement.Should().NotBeNull();
        incomeStatement!.GetCustomAttribute<HttpGetAttribute>()!.Template.Should().Be("income-statement");
        incomeStatement.GetParameters().Should().Contain(p => p.Name == "from");
        incomeStatement.GetParameters().Should().Contain(p => p.Name == "to");
    }

    [Fact]
    public void AccountingReportsController_ExposesNoWriteAction()
    {
        // ASSERT — a report reads the ledger; it never writes it.
        var writeActions = Actions()
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null
                        || m.GetCustomAttribute<HttpPutAttribute>() is not null
                        || m.GetCustomAttribute<HttpDeleteAttribute>() is not null)
            .ToArray();

        writeActions.Should().BeEmpty();
    }
}
