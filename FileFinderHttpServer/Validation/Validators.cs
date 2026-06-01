using FluentValidation;

namespace FileFinderHttpServer.Validation;

public sealed class ProfileUpdateRequestValidator : AbstractValidator<ProfileUpdateRequest>
{
    public ProfileUpdateRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email обязателен")
            .Matches("^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\\.[A-Za-z]{2,}$")
            .WithMessage("Введите корректный email (например, name@example.com)")
            .MaximumLength(200);
    }
}
