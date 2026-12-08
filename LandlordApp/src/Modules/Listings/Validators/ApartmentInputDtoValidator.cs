using FluentValidation;
using Lander.src.Common.Validation;
using Lander.src.Modules.Listings.Dtos.InputDto;
namespace Lander.src.Modules.Listings.Validators;
public class ApartmentInputDtoValidator : AbstractValidator<ApartmentInputDto>
{
    public ApartmentInputDtoValidator()
    {
        RuleFor(x => x.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithCode(ValidationCodes.TitleRequired)
            .MaximumLength(255).WithCode(ValidationCodes.TitleTooLong);

        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithCode(ValidationCodes.DescriptionRequired)
            .MaximumLength(5000).WithCode(ValidationCodes.DescriptionTooLong);

        RuleFor(x => x.Address)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithCode(ValidationCodes.AddressRequired)
            .MaximumLength(255).WithCode(ValidationCodes.AddressTooLong);

        RuleFor(x => x.City)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithCode(ValidationCodes.CityRequired)
            .MaximumLength(100).WithCode(ValidationCodes.CityTooLong);

        RuleFor(x => x.PostalCode)
            .MaximumLength(10).WithCode(ValidationCodes.PostalCodeTooLong)
            .When(x => !string.IsNullOrEmpty(x.PostalCode));

        // No listing type means a rental (the service defaults to Rent), so the rent must be checked then too:
        // before, leaving the type out let a negative rent through.
        RuleFor(x => x.Rent)
            .GreaterThan(0).WithCode(ValidationCodes.RentMustBePositive)
            .When(x => x.ListingType is null or Models.ListingType.Rent);

        RuleFor(x => x.Price)
            .GreaterThan(0).WithCode(ValidationCodes.PriceMustBePositive)
            .When(x => x.ListingType == Models.ListingType.Sale);

        RuleFor(x => x.NumberOfRooms)
            .GreaterThan(0).WithCode(ValidationCodes.RoomsMustBePositive)
            .LessThanOrEqualTo(ApartmentLimits.MaxRooms).WithCode(ValidationCodes.TooManyRooms)
            .When(x => x.NumberOfRooms.HasValue);

        RuleFor(x => x.SizeSquareMeters)
            .GreaterThan(0).WithCode(ValidationCodes.SizeMustBePositive)
            .LessThanOrEqualTo(ApartmentLimits.MaxSizeSquareMeters).WithCode(ValidationCodes.SizeTooLarge)
            .When(x => x.SizeSquareMeters.HasValue);

        RuleFor(x => x.DepositAmount)
            .GreaterThanOrEqualTo(0).WithCode(ValidationCodes.DepositCannotBeNegative)
            .When(x => x.DepositAmount.HasValue);
    }
}

public static class ApartmentLimits
{
    public const int MaxRooms = 50;
    public const int MaxSizeSquareMeters = 10_000;
}

/// <summary>
/// The update had no validator at all, so a negative rent or size went straight to the database
/// (a negative size even ended in a 500). Same limits as on create, for the fields that are sent.
/// </summary>
public class ApartmentUpdateInputDtoValidator : AbstractValidator<ApartmentUpdateInputDto>
{
    public ApartmentUpdateInputDtoValidator()
    {
        RuleFor(x => x.Title!)
            .NotEmpty().WithCode(ValidationCodes.TitleRequired)
            .MaximumLength(255).WithCode(ValidationCodes.TitleTooLong)
            .When(x => x.Title is not null);

        RuleFor(x => x.Description!)
            .NotEmpty().WithCode(ValidationCodes.DescriptionRequired)
            .MaximumLength(5000).WithCode(ValidationCodes.DescriptionTooLong)
            .When(x => x.Description is not null);

        RuleFor(x => x.Address!)
            .MaximumLength(255).WithCode(ValidationCodes.AddressTooLong)
            .When(x => x.Address is not null);

        RuleFor(x => x.City!)
            .MaximumLength(100).WithCode(ValidationCodes.CityTooLong)
            .When(x => x.City is not null);

        RuleFor(x => x.PostalCode!)
            .MaximumLength(10).WithCode(ValidationCodes.PostalCodeTooLong)
            .When(x => !string.IsNullOrEmpty(x.PostalCode));

        RuleFor(x => x.Rent!.Value)
            .GreaterThan(0).WithCode(ValidationCodes.RentMustBePositive)
            .When(x => x.Rent.HasValue && x.ListingType is null or Models.ListingType.Rent);

        RuleFor(x => x.Price!.Value)
            .GreaterThan(0).WithCode(ValidationCodes.PriceMustBePositive)
            .When(x => x.Price.HasValue && x.ListingType == Models.ListingType.Sale);

        RuleFor(x => x.NumberOfRooms!.Value)
            .GreaterThan(0).WithCode(ValidationCodes.RoomsMustBePositive)
            .LessThanOrEqualTo(ApartmentLimits.MaxRooms).WithCode(ValidationCodes.TooManyRooms)
            .When(x => x.NumberOfRooms.HasValue);

        RuleFor(x => x.SizeSquareMeters!.Value)
            .GreaterThan(0).WithCode(ValidationCodes.SizeMustBePositive)
            .LessThanOrEqualTo(ApartmentLimits.MaxSizeSquareMeters).WithCode(ValidationCodes.SizeTooLarge)
            .When(x => x.SizeSquareMeters.HasValue);

        RuleFor(x => x.DepositAmount!.Value)
            .GreaterThanOrEqualTo(0).WithCode(ValidationCodes.DepositCannotBeNegative)
            .When(x => x.DepositAmount.HasValue);
    }
}
