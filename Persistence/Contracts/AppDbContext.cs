using Domain.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Contracts
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<RefreshToken> RefreshToken => Set<RefreshToken>();
        public DbSet<User> User => Set<User>();
        public DbSet<Role> Role => Set<Role>();
        public DbSet<Permission> Permission => Set<Permission>();
        public DbSet<UserRole> UserRole => Set<UserRole>();
        public DbSet<RolePermission> RolePermission => Set<RolePermission>();
        public DbSet<PermissionGroup> PermissionGroup => Set<PermissionGroup>();
        public DbSet<DbVersionHistory> DbVersionHistory => Set<DbVersionHistory>();
        public DbSet<AuditLog> AuditLog => Set<AuditLog>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

            // MassTransit transactional outbox tabloları. Publish edilen mesajlar iş verisiyle aynı
            // SaveChanges/transaction içinde OutboxMessage'a yazılır, ardından arka plan servisi broker'a iletir.
            // Böylece "DB commit oldu ama mesaj kayboldu" ya da "mesaj gitti ama DB rollback oldu" durumları oluşmaz.
            modelBuilder.AddInboxStateEntity();
            modelBuilder.AddOutboxMessageEntity();
            modelBuilder.AddOutboxStateEntity();
        }
    }
}
