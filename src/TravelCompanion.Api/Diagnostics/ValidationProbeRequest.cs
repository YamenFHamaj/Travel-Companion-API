using FluentValidation;

namespace TravelCompanion.Api.Diagnostics;

/// <summary>Non-business endpoint used to verify the shared validation response contract in Sprint 1.</summary>
public sealed record ValidationProbeRequest(string? Name);

public sealed class ValidationProbeRequestValidator : AbstractValidator<ValidationProbeRequest>
{
    public ValidationProbeRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(100);
    }
}
