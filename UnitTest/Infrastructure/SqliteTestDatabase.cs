using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Persistence.Contracts;

namespace UnitTest.Infrastructure
{
    /// <summary>
    /// Sorguların gerçekten SQL'e çevrilebildiğini doğrulamak için gerçek bir (Sqlite in-memory) provider.
    /// </summary>
    public sealed class SqliteTestDatabase : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly IInterceptor[] _interceptors;

        public SqliteTestDatabase(params IInterceptor[] interceptors)
        {
            _interceptors = interceptors;
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            using var context = CreateContext();
            context.Database.EnsureCreated();
        }

        public AppDbContext CreateContext()
        {
            var builder = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection);
            if (_interceptors.Length > 0)
                builder.AddInterceptors(_interceptors);

            return new AppDbContext(builder.Options);
        }

        public void Dispose() => _connection.Dispose();
    }
}
