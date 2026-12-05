using Shared.Constants;
using System.Collections.Generic;

namespace Shared.Helpers
{
    public static class ResponseCodeMapper
    {
        // Her yanıt kodu bir HTTP durum koduna eşlenir. Eşlemesi olmayan kodlar 500 döner;
        // yeni bir ResponseCode eklendiğinde buraya da eklenmelidir.
        private static readonly Dictionary<string, int> Map = new()
        {
            { ResponseCodes.Success, 200 },

            // 400 - İstemci/doğrulama hataları
            { ResponseCodes.ValidationError, 400 },
            { ResponseCodes.EnterValidEmail, 400 },
            { ResponseCodes.EmailCannotBeEmpty, 400 },
            { ResponseCodes.PasswordRequired, 400 },
            { ResponseCodes.IpAddressRequired, 400 },
            { ResponseCodes.FirstNameRequired, 400 },
            { ResponseCodes.LastNameRequired, 400 },
            { ResponseCodes.PasswordTooShort, 400 },
            { ResponseCodes.InvalidPageNumber, 400 },
            { ResponseCodes.InvalidPageSize, 400 },
            { ResponseCodes.IdempotencyKeyMissing, 400 },
            { ResponseCodes.XssDetectedInBody, 400 },
            { ResponseCodes.XssDetectedInQueryString, 400 },
            { ResponseCodes.InvalidJsonFormat, 400 },

            // 401 - Kimlik doğrulama hataları
            { ResponseCodes.UnauthorizedError, 401 },
            { ResponseCodes.EmailOrPasswordWrong, 401 },
            { ResponseCodes.InvalidRefreshToken, 401 },
            { ResponseCodes.InvalidToken, 401 },
            { ResponseCodes.MissingToken, 401 },

            // 403 - Yetki / CSRF hataları
            { ResponseCodes.Forbidden, 403 },
            { ResponseCodes.UserNotActive, 403 },
            { ResponseCodes.CsrfCookieMissing, 403 },
            { ResponseCodes.CsrfHeaderMissing, 403 },
            { ResponseCodes.CsrfValidationFailed, 403 },
            { ResponseCodes.CsrfSignatureInvalid, 403 },

            // 404 / 409 / 413
            { ResponseCodes.UserNotFound, 404 },
            { ResponseCodes.EmailAlreadyExists, 409 },
            { ResponseCodes.RequestAlreadyProcessing, 409 },
            { ResponseCodes.RequestBodyTooLarge, 413 },
            { ResponseCodes.IdempotencyKeyMismatch, 422 },
            { ResponseCodes.UserLockedOut, 423 },

            // 500
            { ResponseCodes.UnexpectedError, 500 },
        };

        public static int GetHttpStatus(string? code)
        {
            if (code == null)
                return 500;

            return Map.TryGetValue(code, out var status) ? status : 500;
        }
    }
}
