using FluentValidation;
using MediatR;
using Shared.Constants;
using Shared.Helpers;
using AppValidationException = Shared.Exceptions.ValidationException;

namespace ApplicationService.Features.Common
{
    public class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
        where TRequest : IRequest<TResponse>
    {
        private readonly IEnumerable<IValidator<TRequest>> _validators;

        public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
        {
            _validators = validators;
        }

        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            if (!_validators.Any())
                return await next();

            var context = new ValidationContext<TRequest>(request);
            var validationResults = await Task.WhenAll(_validators.Select(v => v.ValidateAsync(context, cancellationToken)));
            var failures = validationResults.SelectMany(r => r.Errors).Where(f => f != null).ToList();

            if (failures.Count > 0)
            {
                // FluentValidation hatası uygulamanın kendi ValidationException'ına çevrilir;
                // böylece global hata yöneticisi 400 döner ve alan bazlı hataları istemciye iletir.
                // WithErrorCode ile verilen kodun yerelleştirilmiş mesajı varsa o, yoksa validator mesajı kullanılır.
                var errors = failures
                    .Select(f => $"{f.PropertyName}: {ResolveMessage(f)}")
                    .Distinct()
                    .ToList();

                throw new AppValidationException(ResponseCodes.ValidationError, errors);
            }

            return await next();
        }

        private static string ResolveMessage(FluentValidation.Results.ValidationFailure failure)
        {
            return MessageResolver.TryGetResponseMessage(failure.ErrorCode, out var message)
                ? message
                : failure.ErrorMessage;
        }
    }
}
