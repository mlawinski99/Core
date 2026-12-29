using Core.DataAccessTypes;
using Core.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.UnitTests.Bootstrap;

public class FirstDbContext(DbContextOptions<FirstDbContext> options, IEnumerable<IInterceptor> interceptors, IEncryptor encryptor)
    : BaseDbContext(options, interceptors, encryptor);

public class SecondDbContext(DbContextOptions<SecondDbContext> options, IEnumerable<IInterceptor> interceptors, IEncryptor encryptor)
    : BaseDbContext(options, interceptors, encryptor);
