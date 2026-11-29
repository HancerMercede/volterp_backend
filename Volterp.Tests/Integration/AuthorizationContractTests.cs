using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Integration;

/// <summary>What a rejected request answers: the status code and the message the client reads.</summary>
public class AuthorizationContractTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public AuthorizationContractTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _factory.EnsureSchemaCreated();
    }

    private void SetAuth(string role)
    {
        var token = JwtTestHelper.MintToken(_factory, Guid7TestValues.CompanyA, Guid.NewGuid(), role);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    [Fact]
    public async Task Delete_WithARoleThatCannotDelete_Answers403WithAnExplicitMessage()
    {
        // ARRANGE
        SetAuth("Contabilidad");

        // ACT
        var response = await _client.DeleteAsync($"/api/accounts/{Guid.NewGuid()}");
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT — the client reads this body: an empty 403 leaves it with nothing to show.
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"the body was: {body}");
        body.Should().Contain("Forbidden.");
        body.Should().Contain("contabilidad.delete");
    }

    [Fact]
    public async Task Create_WithARoleThatCannotCreate_Answers403WithAnExplicitMessage()
    {
        // ARRANGE
        SetAuth("Contabilidad");

        // ACT
        var response = await _client.PostAsJsonAsync("/api/accounts",
            new { code = "9003", name = "Rol", accountType = "Asset", isPostable = true, isActive = true });
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"the body was: {body}");
        body.Should().Contain("Forbidden.");
        body.Should().Contain("contabilidad.write");
    }

    [Fact]
    public async Task Delete_WithAdmin_IsAuthorized()
    {
        // ARRANGE
        SetAuth("Admin");

        // ACT
        var response = await _client.DeleteAsync($"/api/accounts/{Guid.NewGuid()}");

        // ASSERT — the account does not exist, but the role passed the authorization.
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, "an Admin can delete.");
    }

    [Fact]
    public async Task Delete_Sales_WithANormalRole_IsForbidden()
    {
        // ARRANGE
        SetAuth("Ventas");

        // ACT
        var response = await _client.DeleteAsync($"/api/sales/{Guid.NewGuid()}");

        // ASSERT — only an Admin or a SuperAdmin deletes a sale.
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/api/employees")]
    [InlineData("/api/suppliers")]
    [InlineData("/api/purchases")]
    [InlineData("/api/accountingtransactions")]
    public async Task Delete_WithAdmin_IsForbidden_WhenTheDeleteIsOfTheOwner(string route)
    {
        // ARRANGE
        SetAuth("Admin");

        // ACT
        var response = await _client.DeleteAsync($"{route}/{Guid.NewGuid()}");

        // ASSERT — the attribute is the highest bar: the matrix sets the floor, the attribute raises it.
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/api/employees")]
    [InlineData("/api/suppliers")]
    [InlineData("/api/purchases")]
    [InlineData("/api/accountingtransactions")]
    public async Task Delete_WithSuperAdmin_IsAuthorized(string route)
    {
        // ARRANGE
        SetAuth("SuperAdmin");

        // ACT
        var response = await _client.DeleteAsync($"{route}/{Guid.NewGuid()}");

        // ASSERT — the row does not exist, but the role passed the authorization.
        response.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, "the SuperAdmin owns the destructive deletes.");
    }

    [Fact]
    public async Task WithoutAToken_TheResponseExplainsThatTheSessionIsNotValid()
    {
        // ARRANGE
        _client.DefaultRequestHeaders.Authorization = null;

        // ACT
        var response = await _client.GetAsync("/api/accounts");
        var body = await response.Content.ReadAsStringAsync();

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        body.Should().Contain("Unauthorized.");
    }

    // The completion of a sale posts the entry of the journal: the chart of
    // accounts of the company is part of that path.

}
