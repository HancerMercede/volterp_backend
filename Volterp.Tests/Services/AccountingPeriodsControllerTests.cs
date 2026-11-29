using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volterp.Api.Controllers;
using Volterp.Api.Helpers;
using Xunit;

namespace Volterp.Tests.Services;

public class AccountingPeriodsControllerTests
{
    private static MethodInfo[] Actions() => typeof(AccountingPeriodsController)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void AccountingPeriodsController_RequiresAuthentication_AndAllowsNoAnonymousAction()
    {
        // ASSERT
        var authorizeAttribute = typeof(AccountingPeriodsController)
            .GetCustomAttribute<AuthorizeAttribute>(inherit: true);

        authorizeAttribute.Should().NotBeNull(
            "AccountingPeriodsController must require authentication at the class level, matching the sibling controllers.");

        var anonymousActions = Actions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(m => m.Name)
            .ToArray();

        anonymousActions.Should().BeEmpty(
            "no public action on AccountingPeriodsController may opt out of the class-level [Authorize] requirement");
    }

    [Fact]
    public void AccountingPeriodsController_IsMappedToTheApiAccountingPeriodsRoute()
    {
        // ASSERT
        var route = typeof(AccountingPeriodsController).GetCustomAttribute<RouteAttribute>();

        route.Should().NotBeNull();
        route!.Template.Should().Be("api/accounting-periods");
    }

    [Fact]
    public void AccountingPeriodsController_WriteActions_RequireAdminOrSuperAdmin()
    {
        // ASSERT - closing a period and reopening it are administrative actions.
        var writeActions = Actions()
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null
                        || m.GetCustomAttribute<HttpPutAttribute>() is not null
                        || m.GetCustomAttribute<HttpDeleteAttribute>() is not null)
            .ToArray();

        writeActions.Should().HaveCount(3, "the controller exposes the create, the close and the reopen.");

        foreach (var action in writeActions)
        {
            var authorizeAttribute = action.GetCustomAttribute<AuthorizeAttribute>();

            authorizeAttribute.Should().NotBeNull(
                $"'{action.Name}' writes the periods and must be authorized.");
            authorizeAttribute!.Roles.Should().Be("Admin,SuperAdmin");
        }
    }

    [Fact]
    public void AccountingPeriodsController_ExposesTheCloseAndTheReopenActions()
    {
        // ASSERT
        var close = Actions().SingleOrDefault(m => m.Name == nameof(AccountingPeriodsController.CloseAccountingPeriod));
        var reopen = Actions().SingleOrDefault(m => m.Name == nameof(AccountingPeriodsController.ReopenAccountingPeriod));

        close.Should().NotBeNull();
        close!.GetCustomAttribute<HttpPostAttribute>()!.Template.Should().Be("{id}/close");

        reopen.Should().NotBeNull();
        reopen!.GetCustomAttribute<HttpPostAttribute>()!.Template.Should().Be("{id}/reopen");
    }

    [Fact]
    public void AccountingPeriodsController_ReadsArePaged()
    {
        // ASSERT
        var list = Actions().SingleOrDefault(m => m.Name == nameof(AccountingPeriodsController.GetAccountingPeriods));

        list.Should().NotBeNull();
        list!.GetParameters().Should().Contain(p => p.ParameterType == typeof(PaginationParameters));
    }
}
