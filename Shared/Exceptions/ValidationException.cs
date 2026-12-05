using System.Collections.Generic;

namespace Shared.Exceptions
{
    public class ValidationException : BaseAppException
    {
        public ValidationException(string code)
            : base(code)
        {
            Errors = new List<string>();
        }

        public ValidationException(string code, IEnumerable<string> errors)
            : base(code)
        {
            Errors = new List<string>(errors);
        }

        /// <summary>
        /// Alan bazlı doğrulama hataları ("Alan: mesaj" biçiminde).
        /// </summary>
        public IReadOnlyList<string> Errors { get; }
    }

}
