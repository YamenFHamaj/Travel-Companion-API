using FluentValidation;
using TravelCompanion.Application.Profiles;

namespace TravelCompanion.Api.Profiles;

public sealed class ProfileWriteModelValidator : AbstractValidator<ProfileWriteModel>
{
    private static readonly string[] AllowedTimeFormats = ["12", "24"];

    public ProfileWriteModelValidator()
    {
        RuleFor(model => model.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(model => model.LastName).NotEmpty().MaximumLength(100);
        RuleFor(model => model.CountryOfResidenceCode).Matches("^[A-Za-z]{2}$").WithMessage("Use an ISO 3166-1 alpha-2 country code.");
        RuleFor(model => model.NationalityCode).Matches("^[A-Za-z]{2}$").WithMessage("Use an ISO 3166-1 alpha-2 country code.");
        RuleFor(model => model.PreferredLanguage).Matches("^[A-Za-z-]{2,10}$").WithMessage("Use a BCP 47 language code.");
        RuleFor(model => model.PreferredCurrency).Matches("^[A-Za-z]{3}$").WithMessage("Use an ISO 4217 currency code.");
        RuleFor(model => model.TimeFormat).Must(AllowedTimeFormats.Contains).WithMessage("Time format must be 12 or 24.");
        RuleFor(model => model.EmergencyWhatsApp).MaximumLength(32).When(model => model.EmergencyWhatsApp is not null);
        RuleFor(model => model.EmergencyWhatsApp).Matches("^\\+[1-9][0-9]{6,20}$").When(model => !string.IsNullOrWhiteSpace(model.EmergencyWhatsApp)).WithMessage("Use an international WhatsApp number, for example +971500000000.");
        RuleFor(model => model.EmergencyEmail).EmailAddress().MaximumLength(254).When(model => !string.IsNullOrWhiteSpace(model.EmergencyEmail));
        RuleFor(model => model.EmergencyMessageTemplate).MaximumLength(1000).When(model => model.EmergencyMessageTemplate is not null);
        RuleForEach(model => model.TravelInterests).MaximumLength(120);
        RuleForEach(model => model.WeatherPreferences).MaximumLength(120);
        RuleForEach(model => model.DietaryPreferences).MaximumLength(120);
        RuleForEach(model => model.TransportPreferences).MaximumLength(120);
        RuleForEach(model => model.TripTypes).MaximumLength(120);
        RuleForEach(model => model.PreferredDestinations).MaximumLength(120);
    }
}
