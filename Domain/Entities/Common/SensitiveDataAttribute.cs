using System;

namespace Domain.Entities.Common
{
    /// <summary>
    /// Değeri audit log'a yazılmaması gereken alanları işaretler (şifre hash'i, token vb.).
    /// Audit kaydında alanın değiştiği görünür ancak değeri maskelenir.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class SensitiveDataAttribute : Attribute
    {
    }
}
