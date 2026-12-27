using Core.IntegrationTests.Shared.Fixtures;
using Xunit;

namespace Core.InfrastructureTests.Bootstrap.Collections;

[CollectionDefinition("Bootstrap")]
public class BootstrapTestCollection : ICollectionFixture<PostgresFixture>;
