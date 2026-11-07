using Microsoft.AspNetCore.Authorization;
using Volterp.Application.DTOs;

namespace Volterp.Api.Extensions;

/// <summary>The body a rejected request answers with: the same error shape the client already reads.</summary>
public static class AuthorizationErrorMessages
{
    public static Task WriteForbiddenAsync(HttpContext context)
    {
        var required = RequiredRoles(context);
        var message = $"Your role cannot {Verb(context.Request.Method)} {Resource(context.Request.Path)}. " +
                      $"This operation requires the {required} role.";

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";

        return context.Response.WriteAsJsonAsync(new ErrorResponse(message));
    }

    public static Task WriteChallengeAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        context.Response.Headers.WWWAuthenticate = "Bearer";

        return context.Response.WriteAsJsonAsync(new ErrorResponse("Your session is not valid. Sign in again."));
    }

    private static string RequiredRoles(HttpContext context)
    {
        var roles = context.GetEndpoint()?.Metadata
            .OfType<IAuthorizeData>()
            .Select(data => data.Roles)
            .Where(roles => !string.IsNullOrWhiteSpace(roles))
            .SelectMany(roles => roles!.Split(','))
            .Select(role => role.Trim())
            .Where(role => role.Length > 0)
            .Distinct()
            .ToList() ?? new List<string>();

        return roles.Count switch
        {
            0 => "an authorized",
            1 => roles[0],
            _ => string.Join(" or ", roles)
        };
    }

    private static string Verb(string method) => method switch
    {
        "DELETE" => "delete",
        "POST" => "create",
        "PUT" => "update",
        "PATCH" => "update",
        _ => "reach"
    };

    private static string Resource(PathString path)
    {
        var segment = path.Value?
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .SkipWhile(segment => !segment.Equals("api", StringComparison.OrdinalIgnoreCase))
            .Skip(1)
            .FirstOrDefault(segment => !segment.StartsWith('{'));

        return string.IsNullOrWhiteSpace(segment) ? "this resource" : segment.Replace('-', ' ');
    }
}
