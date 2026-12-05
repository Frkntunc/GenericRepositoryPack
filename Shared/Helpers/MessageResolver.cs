using Shared.Resources;
using System.Resources;

namespace Shared.Helpers
{
    public static class MessageResolver
    {
        private static readonly ResourceManager ResponseManager = ResponseMessagesResources.ResourceManager;

        /// <summary>
        /// Kodun o anki UI kültürüne göre yerelleştirilmiş mesajını döner; kaynak yoksa kodun kendisini döner.
        /// </summary>
        public static string GetResponseMessage(string code)
        {
            return TryGetResponseMessage(code, out var message) ? message : code;
        }

        /// <summary>
        /// Kod için kaynak dosyasında bir mesaj varsa true döner.
        /// </summary>
        public static bool TryGetResponseMessage(string? code, out string message)
        {
            message = string.Empty;

            if (string.IsNullOrWhiteSpace(code))
                return false;

            var msg = ResponseManager.GetString(code);
            if (string.IsNullOrWhiteSpace(msg))
                return false;

            message = msg;
            return true;
        }
    }
}
