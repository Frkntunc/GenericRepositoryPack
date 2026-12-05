using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domain.Entities.Common
{
    public abstract class Entity<TEntity, TId> : EntityBase
    {
        [Key]
        public TId Id { get; set; } = default!;
    }
}
