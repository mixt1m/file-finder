using FluentValidation;
using FluentValidation.Results;
using FileFinderHttpServer.Core;

namespace FileFinderHttpServer.Middleware;

public sealed class ValidationMiddleware(IServiceProvider sp) : BaseMiddleware
{
    protected override async Task InvokeCoreAsync(HttpContextEx ctx, Func<Task> next, CancellationToken ct)
    {
        if (ctx.BoundModel is not null)
        {
            var modelType = ctx.BoundModel.GetType();
            var validatorType = typeof(AbstractValidator<>).MakeGenericType(modelType);
            var validator = sp.GetService(validatorType);
            if (validator is not null)
            {
                var validate = validator.GetType().GetMethod("Validate", new[] { modelType });
                var result = (ValidationResult)validate!.Invoke(validator, new[] { ctx.BoundModel })!;
                if (!result.IsValid)
                {
                    throw new ValidationException(result.Errors.Select(e => e.ErrorMessage));
                }
            }
        }
        await next();
    }
}

