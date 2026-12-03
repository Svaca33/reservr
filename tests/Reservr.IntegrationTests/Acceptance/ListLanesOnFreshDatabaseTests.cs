namespace Reservr.IntegrationTests.Acceptance;

/// <summary>Spec 0002, R5: needs a fresh, empty database, so it has an app of its own.</summary>
[Collection(FreshDatabaseAcceptanceCollection.Name)]
public sealed class ListLanesOnFreshDatabaseTests(AcceptanceAppFixture fixture)
{
    [Fact]
    public async Task R5_E1()
    {
        using var response = await fixture.Api.GetAsync("/lanes");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("[]", await response.Content.ReadAsStringAsync());
    }
}
