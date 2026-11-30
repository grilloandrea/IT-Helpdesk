namespace Helpdesk.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class ApiIntegrationCollection : ICollectionFixture<IntegrationTestHost>
{
    public const string Name = "API integration";
}
