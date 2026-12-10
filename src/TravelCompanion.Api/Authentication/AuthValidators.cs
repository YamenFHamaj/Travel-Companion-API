using FluentValidation;
using TravelCompanion.Application.Identity;

namespace TravelCompanion.Api.Authentication;

public sealed class RegisterModelValidator : AbstractValidator<RegisterModel>
{
    public RegisterModelValidator()
    {
        RuleFor(model => model.Email).EmailAddress().MaximumLength(254);
        RuleFor(model => model.Password).MinimumLength(8).Matches("[A-Z]").Matches("[a-z]").Matches("[0-9]").Matches("[^a-zA-Z0-9]");
    }
}

public sealed class LoginModelValidator : AbstractValidator<LoginModel>
{
    public LoginModelValidator() { RuleFor(model => model.Email).Must(email => string.Equals(email?.Trim(), "admin", StringComparison.OrdinalIgnoreCase) || (!string.IsNullOrWhiteSpace(email) && System.Text.RegularExpressions.Regex.IsMatch(email, "^[^\\s@]+@[^\\s@]+\\.[^\\s@]+$"))).WithMessage("Enter a valid email address."); RuleFor(model => model.Password).NotEmpty(); }
}

public sealed class VerifyEmailModelValidator : AbstractValidator<VerifyEmailModel>
{
    public VerifyEmailModelValidator() { RuleFor(model => model.Email).EmailAddress(); RuleFor(model => model.Code).Matches("^[0-9]{6}$"); }
}

public sealed class ResetPasswordModelValidator : AbstractValidator<ResetPasswordModel>
{
    public ResetPasswordModelValidator() { RuleFor(model => model.Email).EmailAddress(); RuleFor(model => model.Code).Matches("^[0-9]{6}$"); RuleFor(model => model.NewPassword).MinimumLength(8).Matches("[A-Z]").Matches("[a-z]").Matches("[0-9]").Matches("[^a-zA-Z0-9]"); }
}
