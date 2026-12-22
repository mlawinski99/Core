using Core.IntegrationTests.Shared.Fixtures;
using Xunit;

namespace Core.InfrastructureTests.BackgroundJobs.Collections;

[CollectionDefinition("BackgroundJobs")]
public class BackgroundJobsTestCollection : ICollectionFixture<PostgresFixture>;
