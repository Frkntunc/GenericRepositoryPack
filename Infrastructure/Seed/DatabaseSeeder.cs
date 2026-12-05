using ApplicationService.Features.Commands.CommandValidators.Users;
using ApplicationService.Repositories.Common;
using ApplicationService.SharedKernel.Auth.Common;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Persistence.Contracts;
using Shared.Options;
using Shared.Static;

namespace Infrastructure.Seed
{
    /// <summary>
    /// Uygulamanın ihtiyaç duyduğu izinleri ve tüm izinlere sahip "Admin" rolünü oluşturur;
    /// yapılandırılmışsa ilk yönetici hesabını açar. Tekrar çalıştırılması güvenlidir (idempotent).
    /// </summary>
    public class DatabaseSeeder
    {
        public const string AdminRoleName = "Admin";
        public const string UserManagementGroupName = "User Management";

        private readonly AppDbContext _dbContext;
        private readonly IUnitOfWork _unitOfWork;
        private readonly IPasswordHasher _passwordHasher;
        private readonly SeedOptions _options;
        private readonly ILogger<DatabaseSeeder> _logger;

        public DatabaseSeeder(
            AppDbContext dbContext,
            IUnitOfWork unitOfWork,
            IPasswordHasher passwordHasher,
            IOptions<SeedOptions> options,
            ILogger<DatabaseSeeder> logger)
        {
            _dbContext = dbContext;
            _unitOfWork = unitOfWork;
            _passwordHasher = passwordHasher;
            _options = options.Value;
            _logger = logger;
        }

        public async Task SeedAsync(CancellationToken cancellationToken = default)
        {
            var adminRole = await SeedPermissionsAndAdminRoleAsync(cancellationToken);
            await SeedAdminUserAsync(adminRole, cancellationToken);
        }

        private async Task<Role> SeedPermissionsAndAdminRoleAsync(CancellationToken cancellationToken)
        {
            var group = await _dbContext.PermissionGroup
                .FirstOrDefaultAsync(g => g.Name == UserManagementGroupName, cancellationToken);

            if (group is null)
            {
                group = PermissionGroup.Create(UserManagementGroupName);
                _dbContext.PermissionGroup.Add(group);
            }

            var permissionNames = Permissions.All.ToList();
            var permissions = await _dbContext.Permission
                .Where(p => permissionNames.Contains(p.Name))
                .ToListAsync(cancellationToken);

            foreach (var name in permissionNames.Where(n => permissions.All(p => p.Name != n)))
            {
                var permission = Permission.Create(name, null, group);
                _dbContext.Permission.Add(permission);
                permissions.Add(permission);
                _logger.LogInformation("Seeding permission {Permission}", name);
            }

            var adminRole = await _dbContext.Role
                .Include(r => r.RolePermissions)
                .FirstOrDefaultAsync(r => r.Name == AdminRoleName, cancellationToken);

            if (adminRole is null)
            {
                adminRole = Role.Create(AdminRoleName, "Tüm izinlere sahip yönetici rolü");
                _dbContext.Role.Add(adminRole);
                _logger.LogInformation("Seeding role {Role}", AdminRoleName);
            }

            foreach (var permission in permissions)
            {
                adminRole.GrantPermission(permission);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return adminRole;
        }

        private async Task SeedAdminUserAsync(Role adminRole, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_options.AdminEmail) || string.IsNullOrWhiteSpace(_options.AdminPassword))
                return;

            if (_options.AdminPassword.Length < CreateUserCommandValidator.PasswordMinLength)
            {
                _logger.LogWarning("Seed admin password is shorter than {Min} characters; admin user was not created.",
                    CreateUserCommandValidator.PasswordMinLength);
                return;
            }

            var exists = await _dbContext.User.AnyAsync(u => u.Email == _options.AdminEmail, cancellationToken);
            if (exists)
                return;

            var admin = User.Create(
                _options.AdminEmail,
                _options.AdminFirstName,
                _options.AdminLastName,
                _passwordHasher.HashPassword(_options.AdminPassword));

            admin.AssignRole(adminRole);
            _dbContext.User.Add(admin);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Seeded admin user {Email}", _options.AdminEmail);
        }
    }
}
