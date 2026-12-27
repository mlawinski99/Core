using Core.CQRS;
using Core.ResultPattern;

namespace Core.UnitTests.Bootstrap;

public record CacheableQuery(int Value) : IQuery<Result<int>>, ICacheable
{
    public string CacheKey => $"{Value}";
    public TimeSpan CacheExpiration => TimeSpan.FromMinutes(5);
}

internal sealed class CacheableQueryHandler : IQueryHandler<CacheableQuery, Result<int>>
{
    public Task<Result<int>> Handle(CacheableQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result<int>.Success(query.Value));
}
