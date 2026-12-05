using ApplicationService.Services;
using ApplicationService.SharedKernel.Auth;
using ApplicationService.SharedKernel.Auth.Common;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Repositories.Common;
using Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Persistence.Interceptors;
using Shared.Options;
using Shared.Static;
using Users.Infrastructure.Repositories;

namespace UnitTest.Infrastructure
{
    public sealed class AuditAndSeedTests : IDisposable
    {
        private readonly SqliteTestDatabase _database;

        public AuditAndSeedTests()
        {
            var userContext = new Mock<IUserContext>();
            userContext.Setup(u => u.UserId).Returns("42");
            _database = new SqliteTestDatabase(new AuditInterceptor(userContext.Object));
        }

        [Fact]
        public async Task PasswordHash_IsRedactedInAuditLog()
        {
            await using (var context = _database.CreateContext())
            {
                context.User.Add(User.Create("ada@example.com", "Ada", "Lovelace", "SECRET-HASH"));
                await context.SaveChangesAsync();
            }

            await using (var context = _database.CreateContext())
            {
                var user = await context.User.SingleAsync();
                user.SetPasswordHash("NEW-SECRET-HASH");
                await context.SaveChangesAsync();
            }

            await using (var context = _database.CreateContext())
            {
                var logs = await context.AuditLog.AsNoTracking().ToListAsync();
                logs.Should().HaveCount(2);
                logs.Should().OnlyContain(l => !(l.NewValues ?? "").Contains("SECRET-HASH") && !(l.OldValues ?? "").Contains("SECRET-HASH"));

                var update = logs.Single(l => l.Type == "Modified");
                update.AffectedColumns.Should().Contain(nameof(User.PasswordHash));
                update.NewValues.Should().Contain(AuditInterceptor.RedactedValue);
                update.PrimaryKey.Should().NotBeNullOrEmpty();
            }
        }

        [Fact]
        public async Task RepositoryUpdate_OnTrackedEntity_OnlyUpdatesChangedColumns()
        {
            await using (var context = _database.CreateContext())
            {
                context.User.Add(User.Create("ada@example.com", "Ada", "Lovelace", "hash"));
                await context.SaveChangesAsync();
            }

            await using (var context = _database.CreateContext())
            {
                var user = await context.User.SingleAsync();
                user.RecordLogin("10.0.0.1");
                new UserRepository(context).Update(user);

                var entry = context.Entry(user);
                entry.Property(u => u.LastLoginIp).IsModified.Should().BeTrue();
                entry.Property(u => u.PasswordHash).IsModified.Should().BeFalse();
                entry.Property(u => u.Email).IsModified.Should().BeFalse();
            }
        }

        [Fact]
        public async Task Seeder_CreatesPermissionsAdminRoleAndAdmin_AndIsIdempotent()
        {
            var options = Options.Create(new SeedOptions { AdminEmail = "admin@example.com", AdminPassword = "Adm1nPassw0rd!" });

            for (var i = 0; i < 2; i++)
            {
                await using var context = _database.CreateContext();
                var unitOfWork = new UnitOfWork(context, Mock.Of<IUserContext>(u => u.UserId == "0"));
                var seeder = new DatabaseSeeder(context, unitOfWork, new PasswordHasher(), options, NullLogger<DatabaseSeeder>.Instance);
                await seeder.SeedAsync();
            }

            await using (var context = _database.CreateContext())
            {
                (await context.Permission.CountAsync()).Should().Be(Permissions.All.Count);
                (await context.Role.CountAsync()).Should().Be(1);
                (await context.User.CountAsync()).Should().Be(1);

                var admin = await new UserRepository(context).GetByIdWithRolesAsync((await context.User.SingleAsync()).Id);
                UserPermissionService.ExtractPermissions(admin!).Should().BeEquivalentTo(Permissions.All);
                new PasswordHasher().VerifyPassword(admin!.PasswordHash, "Adm1nPassw0rd!").Should().Be(PasswordVerification.Success);
            }
        }

        [Fact]
        public async Task Seeder_WithoutAdminCredentials_DoesNotCreateUser()
        {
            await using var context = _database.CreateContext();
            var seeder = new DatabaseSeeder(context, new UnitOfWork(context, Mock.Of<IUserContext>(u => u.UserId == "0")),
                new PasswordHasher(), Options.Create(new SeedOptions()), NullLogger<DatabaseSeeder>.Instance);

            await seeder.SeedAsync();

            (await context.User.CountAsync()).Should().Be(0);
            (await context.Role.CountAsync()).Should().Be(1);
        }

        public void Dispose() => _database.Dispose();
    }
}
