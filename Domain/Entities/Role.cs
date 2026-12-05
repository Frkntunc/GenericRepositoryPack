using Domain.Entities.Common;
using Shared.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities
{
    public class Role : Entity<Role,long>, IAuditableEntity
    {
        public string Name { get; private set; } = null!;
        public string? Description { get; private set; }
        public StatusType Status { get; private set; }

        public ICollection<UserRole> UserRoles { get; private set; } = new List<UserRole>();
        public ICollection<RolePermission> RolePermissions { get; private set; } = new List<RolePermission>();

        private Role() { }

        public static Role Create(string name, string? description) =>
            new() { Name = name, Description = description, Status = StatusType.Available };

        public void GrantPermission(Permission permission)
        {
            if (RolePermissions.Any(rp => rp.Permission == permission || (permission.Id != 0 && rp.PermissionId == permission.Id)))
                return;

            RolePermissions.Add(RolePermission.Create(this, permission));
        }
    }
}
