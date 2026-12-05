using ApplicationService.Repositories;
using Domain.Entities;
using Moq;

namespace UnitTest.Mocks
{
    public static class MockUserRepository
    {
        public const string ExistingEmail = "deneme@deneme.com";

        /// <summary>
        /// Bellek içi kullanıcı listesiyle çalışan bir IUserRepository mock'u döner.
        /// </summary>
        public static Mock<IUserRepository> GetUserRepository(List<User>? userList = null)
        {
            userList ??= new List<User>
            {
                User.Create(ExistingEmail, "Deneme", "Deneme", "passwordhash")
            };

            var mockRepo = new Mock<IUserRepository>();

            mockRepo.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => userList);

            mockRepo.Setup(x => x.GetByIdAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((long id, CancellationToken _) => userList.SingleOrDefault(a => a.Id == id)!);

            mockRepo.Setup(x => x.ExistsByEmailAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((string email, CancellationToken _) =>
                    userList.Any(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase)));

            mockRepo.Setup(x => x.AddAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((User user, CancellationToken _) =>
                {
                    userList.Add(user);
                    return user;
                });

            return mockRepo;
        }
    }
}
