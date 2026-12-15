using System.Text.Json;
using FluentValidation;
using TravelCompanion.Application.Trips;

namespace TravelCompanion.Api.Trips;

public sealed class TripItineraryWriteModelValidator : AbstractValidator<TripItineraryWriteModel>
{
    public const int MaximumStopsPerDay = 50;
    public const int MaximumStopsPerTrip = 500;

    public TripItineraryWriteModelValidator()
    {
        RuleFor(model => model.ExpectedVersion).GreaterThanOrEqualTo(0);
        RuleFor(model => model.Days).NotNull();
        RuleFor(model => model.Days)
            .Must(days => days.Select(day => day.DayIndex).Distinct().Count() == days.Count).WithMessage("Each day index can only appear once.")
            .Must(days => days.Sum(day => day.Stops?.Count ?? 0) <= MaximumStopsPerTrip).WithMessage($"A trip can have at most {MaximumStopsPerTrip} stops.")
            .When(model => model.Days is not null);
        RuleForEach(model => model.Days).SetValidator(new TripItineraryDayModelValidator());
    }
}

public sealed class TripItineraryDayModelValidator : AbstractValidator<TripItineraryDayModel>
{
    public TripItineraryDayModelValidator()
    {
        // Trips are limited to 30 days by TripWriteModelValidator; the service also checks the trip's own day count.
        RuleFor(day => day.DayIndex).InclusiveBetween(0, 29);
        RuleFor(day => day.Stops).NotNull().Must(stops => stops.Count <= TripItineraryWriteModelValidator.MaximumStopsPerDay)
            .WithMessage($"A day can have at most {TripItineraryWriteModelValidator.MaximumStopsPerDay} stops.");
        RuleForEach(day => day.Stops).SetValidator(new TripStopModelValidator());
    }
}

public sealed class TripStopModelValidator : AbstractValidator<TripStopModel>
{
    public const int MaximumExtrasBytes = 16 * 1024;

    public TripStopModelValidator()
    {
        RuleFor(stop => stop.Name).NotEmpty().MaximumLength(200);
        RuleFor(stop => stop.Time).Matches("^([01][0-9]|2[0-3]):[0-5][0-9]$").When(stop => !string.IsNullOrWhiteSpace(stop.Time));
        RuleFor(stop => stop.Detail).MaximumLength(1000);
        RuleFor(stop => stop.Description).MaximumLength(2000);
        RuleFor(stop => stop.DurationText).MaximumLength(80);
        RuleFor(stop => stop.Icon).MaximumLength(16);
        RuleFor(stop => stop.Cost).GreaterThanOrEqualTo(0).When(stop => stop.Cost.HasValue);
        RuleFor(stop => stop.Latitude).InclusiveBetween(-90, 90).When(stop => stop.Latitude.HasValue);
        RuleFor(stop => stop.Longitude).InclusiveBetween(-180, 180).When(stop => stop.Longitude.HasValue);
        RuleFor(stop => stop.MapQuery).MaximumLength(300);
        RuleFor(stop => stop.TravelFromPrevious).MaximumLength(200);
        RuleFor(stop => stop.Extras)
            .Must(extras => extras!.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Null).WithMessage("Extras must be a JSON object.")
            .Must(extras => extras!.Value.GetRawText().Length <= MaximumExtrasBytes).WithMessage($"Extras cannot exceed {MaximumExtrasBytes} characters.")
            .When(stop => stop.Extras.HasValue);
    }
}
