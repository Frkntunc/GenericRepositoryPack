namespace Shared.Static
{
    /// <summary>
    /// Uygulamadaki izin adları. [HasPermission] attribute'u ve seed işlemi bu sabitleri kullanır.
    /// </summary>
    public static class Permissions
    {
        public const string GetUsers = "getusers";
        public const string GetUser = "getuser";
        public const string CreateUser = "createuser";

        public static readonly IReadOnlyList<string> All = new[] { GetUsers, GetUser, CreateUser };
    }
}
