using ApplicationService.SharedKernel.Auth.Common;
using Domain.Entities;
using FluentAssertions;
using Infrastructure.Repositories.Common;
using MassTransit.EntityFrameworkCoreIntegration;
using Moq;
using Users.Infrastructure.Repositories;

namespace UnitTest.Infrastructure
{
    public sealed class OutboxPagingAndUtcTests : IDisposable
    {
        private readonly SqliteTestDatabase _database = new();

        [Fact]
        public void Model_ContainsTransactionalOutboxTables()
        {
            using var context = _database.CreateContext();

            context.Model.FindEntityType(typeof(MassTransit.EntityFrameworkCoreIntegration.OutboxMessage)).Should().NotBeNull();
            context.Model.FindEntityType(typeof(OutboxState)).Should().NotBeNull();
            context.Model.FindEntityType(typeof(InboxState)).Should().NotBeNull();
        }

        [Fact]
        public async Task GetPagedAsync_ReturnsStableSlice_AndTotalCount()
        {
            await using (var context = _database.CreateContext())
            {
                for (var i = 1; i <= 25; i++)
                    context.User.Add(User.Create($"user{i:D2}@example.com", "First", "Last", "hash"));
                await context.SaveChangesAsync();
            }

            await using (var context = _database.CreateContext())
            {
                var repository = new UserRepository(context);

                var (page2, total) = await repository.GetPagedAsync(2, 10);
                total.Should().Be(25);
                page2.Select(u => u.Email).Should().Equal(Enumerable.Range(11, 10).Select(i => $"user{i:D2}@example.com"));

                var (page3, _) = await repository.GetPagedAsync(3, 10);
                page3.Should().HaveCount(5);
            }
        }

        [Fact]
        public async Task UnitOfWork_StampsUtcTimes_AndCurrentUser()
        {
            var userContext = new Mock<IUserContext>();
            userContext.Setup(u => u.UserId).Returns("42");

            await using var context = _database.CreateContext();
            var user = User.Create("ada@example.com", "Ada", "Lovelace", "hash");
            context.User.Add(user);

            await new UnitOfWork(context, userContext.Object).SaveChangesAsync();

            user.CreatedOn.Kind.Should().Be(DateTimeKind.Utc);
            user.CreatedOn.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
            user.CreatedBy.Should().Be(42);
        }

        public void Dispose() => _database.Dispose();
    }
}
