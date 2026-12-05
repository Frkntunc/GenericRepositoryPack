using Domain.Entities.Common;

namespace Domain.Entities
{
    public class RefreshToken : Entity<RefreshToken, Guid>
    {
        private RefreshToken(string userId, string tokenHash, DateTime expiryDate)
        {
            TokenHash = tokenHash;
            UserId = userId;
            ExpiryDate = expiryDate;
            IsRevoked = false;
        }

        /// <summary>
        /// Token'ın SHA-256 hash'i (hex). Ham token veritabanında saklanmaz; sadece istemciye verilir.
        /// </summary>
        [SensitiveData]
        public string TokenHash { get; private set; } = null!;
        public string UserId { get; private set; } = null!;
        public DateTime ExpiryDate { get; private set; }
        public bool IsRevoked { get; private set; } = false;
        public bool IsExpired => DateTime.UtcNow >= ExpiryDate;

        public static RefreshToken Create(string userId, string tokenHash, DateTime expiryDate)
        {
            return new RefreshToken(userId, tokenHash, expiryDate);
        }

        public void ChangeRevokeStatus(bool status)
        {
            IsRevoked = status;
        }
    }
}
