using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volterp.Api.Controllers;
using Xunit;

namespace Volterp.Tests.Services;

public class AccountsControllerTests
{
    private static MethodInfo[] Actions() => typeof(AccountsController)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void AccountsController_RequiresAuthentication_AndAllowsNoAnonymousAction()
    {
        // ASSERT
        var authorizeAttribute = typeof(AccountsController)
            .GetCustomAttribute<AuthorizeAttribute>(inherit: true);

        authorizeAttribute.Should().NotBeNull(
            "AccountsController must require authentication at the class level, matching the sibling controllers.");

        var anonymousActions = Actions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(m => m.Name)
            .ToArray();

        anonymousActions.Should().BeEmpty(
            "no public action on AccountsController may opt out of the class-level [Authorize] requirement");
    }

    [Fact]
    public void AccountsController_IsMappedToTheApiAccountsRoute()
    {
        // ASSERT
        var route = typeof(AccountsController).GetCustomAttribute<RouteAttribute>();

        route.Should().NotBeNull();
        route!.Template.Should().Be("api/accounts");
    }

    [Fact]
    public void AccountsController_WriteActions_RequireAdminOrSuperAdmin()
    {
        // ASSERT
        var writeActions = Actions()
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null
                        || m.GetCustomAttribute<HttpPutAttribute>() is not null)
            .ToArray();

        writeActions.Should().NotBeEmpty("the controller exposes the write actions of the chart of accounts.");

        foreach (var action in writeActions)
        {
            var authorizeAttribute = action.GetCustomAttribute<AuthorizeAttribute>();

            authorizeAttribute.Should().NotBeNull(
                $"'{action.Name}' writes the chart of accounts and must be authorized.");
            authorizeAttribute!.Roles.Should().Be("Admin,SuperAdmin");
        }
    }

    [Fact]
    public void AccountsController_DeleteAction_RequiresAdminOrSuperAdmin()
    {
        // ASSERT
        var deleteActions = Actions()
            .Where(m => m.GetCustomAttribute<HttpDeleteAttribute>() is not null)
            .ToArray();

        deleteActions.Should().NotBeEmpty("the controller exposes the delete action of the chart of accounts.");

        foreach (var action in deleteActions)
        {
            var authorizeAttribute = action.GetCustomAttribute<AuthorizeAttribute>();

            authorizeAttribute.Should().NotBeNull(
                $"'{action.Name}' deletes an account and must be authorized.");
            authorizeAttribute!.Roles.Should().Be("Admin,SuperAdmin");
        }
    }
}
