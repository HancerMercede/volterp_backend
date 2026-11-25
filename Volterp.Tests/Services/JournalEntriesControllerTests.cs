using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volterp.Api.Controllers;
using Volterp.Api.Helpers;
using Xunit;

namespace Volterp.Tests.Services;

public class JournalEntriesControllerTests
{
    private static MethodInfo[] Actions() => typeof(JournalEntriesController)
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

    [Fact]
    public void JournalEntriesController_RequiresAuthentication_AndAllowsNoAnonymousAction()
    {
        // ASSERT
        var authorizeAttribute = typeof(JournalEntriesController)
            .GetCustomAttribute<AuthorizeAttribute>(inherit: true);

        authorizeAttribute.Should().NotBeNull(
            "JournalEntriesController must require authentication at the class level, matching the sibling controllers.");

        var anonymousActions = Actions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(m => m.Name)
            .ToArray();

        anonymousActions.Should().BeEmpty(
            "no public action on JournalEntriesController may opt out of the class-level [Authorize] requirement");
    }

    [Fact]
    public void JournalEntriesController_IsMappedToTheApiJournalEntriesRoute()
    {
        // ASSERT
        var route = typeof(JournalEntriesController).GetCustomAttribute<RouteAttribute>();

        route.Should().NotBeNull();
        route!.Template.Should().Be("api/journal-entries");
    }

    [Fact]
    public void JournalEntriesController_WriteActions_RequireAdminOrSuperAdmin()
    {
        // ASSERT
        var writeActions = Actions()
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null
                        || m.GetCustomAttribute<HttpPutAttribute>() is not null
                        || m.GetCustomAttribute<HttpDeleteAttribute>() is not null)
            .ToArray();

        writeActions.Should().HaveCount(4, "the controller exposes the write actions of the journal.");

        foreach (var action in writeActions)
        {
            var authorizeAttribute = action.GetCustomAttribute<AuthorizeAttribute>();

            authorizeAttribute.Should().NotBeNull(
                $"'{action.Name}' writes the journal and must be authorized.");
            authorizeAttribute!.Roles.Should().Be("Admin,SuperAdmin");
        }
    }

    [Fact]
    public void JournalEntriesController_ExposesTheReverseAction()
    {
        // ASSERT — a posted entry is corrected by a reversal, never by an edit.
        var reverse = Actions().SingleOrDefault(m => m.Name == nameof(JournalEntriesController.ReverseJournalEntry));

        reverse.Should().NotBeNull();
        reverse!.GetCustomAttribute<HttpPostAttribute>()!.Template.Should().Be("{id}/reverse");
    }

    [Fact]
    public void JournalEntriesController_ReadsArePaged()
    {
        // ASSERT
        var list = Actions().SingleOrDefault(m => m.Name == nameof(JournalEntriesController.GetAllJournalEntries));

        list.Should().NotBeNull();
        list!.GetParameters().Should().Contain(p => p.ParameterType == typeof(PaginationParameters));
    }
}
