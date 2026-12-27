using Core.DataAccessTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.UnitTests.Bootstrap;

public class FirstDbContext(DbContextOptions<FirstDbContext> options, IEnumerable<IInterceptor> interceptors)
    : BaseDbContext(options, interceptors);

public class SecondDbContext(DbContextOptions<SecondDbContext> options, IEnumerable<IInterceptor> interceptors)
    : BaseDbContext(options, interceptors);
