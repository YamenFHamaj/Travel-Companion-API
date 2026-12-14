using FluentValidation;
using TravelCompanion.Application.Trips;

namespace TravelCompanion.Api.Trips;

public sealed class TripWriteModelValidator : AbstractValidator<TripWriteModel>
{
    public TripWriteModelValidator()
    {
        RuleFor(model => model.Name).NotEmpty().MaximumLength(160);
        RuleFor(model => model.CurrencyCode).Matches("^[A-Za-z]{3}$");
        RuleFor(model => model.StartDate).NotEqual(default(DateOnly));
        RuleFor(model => model.Days).InclusiveBetween(1, 30);
        RuleFor(model => model.Adults).InclusiveBetween(1, 20);
        RuleFor(model => model.Children).InclusiveBetween(0, 20);
        RuleFor(model => model.Infants).InclusiveBetween(0, 10);
        RuleFor(model => model.Women).GreaterThanOrEqualTo(0);
        RuleFor(model => model.Men).GreaterThanOrEqualTo(0);
        RuleFor(model => model).Must(model => model.Women + model.Men <= model.Adults).WithMessage("Women and men cannot exceed adults.");
        RuleFor(model => model.Budget).GreaterThanOrEqualTo(0);
        RuleFor(model => model.Destinations).NotEmpty().Must(items => items.Count <= 30);
        RuleForEach(model => model.Destinations).SetValidator(new TripDestinationWriteModelValidator());
    }
}

public sealed class TripDestinationWriteModelValidator : AbstractValidator<TripDestinationWriteModel>
{
    public TripDestinationWriteModelValidator()
    {
        RuleFor(model => model.CountryCode).Matches("^[A-Za-z]{2}$");
        RuleFor(model => model.CityName).NotEmpty().MaximumLength(160);
        RuleFor(model => model.Order).InclusiveBetween(1, 30);
    }
}
