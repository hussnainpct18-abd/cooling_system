using FluentValidation;
using StorageAlerts.Domain.Enums;

namespace StorageAlerts.Application.Rooms;

/// <summary>Rules shared by create and update.</summary>
public abstract class RoomRequestValidator<T> : AbstractValidator<T> where T : IRoomRequest
{
    protected RoomRequestValidator()
    {
        RuleFor(x => x.LocationId).GreaterThan(0).WithMessage("Choose a location.");
        RuleFor(x => x.Code).NotEmpty().MaximumLength(20)
            .Matches("^[A-Za-z0-9-]+$").WithMessage("Use letters, digits and '-' only, e.g. 'KHI-03'.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.CoolingCapacityC).InclusiveBetween(0m, 100m);
        RuleFor(x => x.HeatingCapacityC).InclusiveBetween(0m, 100m);
        RuleFor(x => x.DehumidifyCapacityPct).InclusiveBetween(0m, 100m);
        RuleFor(x => x.StorageCapacity).GreaterThan(0m).When(x => x.StorageCapacity is not null);
        RuleFor(x => x.CapacityUnit).NotEmpty().WithMessage("Give the unit of the capacity, e.g. 'pallets'.")
            .When(x => x.StorageCapacity is not null);
        RuleFor(x => x.CapacityUnit).MaximumLength(20);
    }
}

public sealed class CreateRoomRequestValidator : RoomRequestValidator<CreateRoomRequest>
{
    public CreateRoomRequestValidator()
    {
        RuleFor(x => x.MinTempC).InclusiveBetween(-60m, 60m);
        RuleFor(x => x.MaxTempC).InclusiveBetween(-60m, 60m)
            .GreaterThan(x => x.MinTempC).WithMessage("Max temperature must be above min temperature.");
        RuleFor(x => x.MinHumidityPct).InclusiveBetween(0m, 100m);
        RuleFor(x => x.MaxHumidityPct).InclusiveBetween(0m, 100m)
            .GreaterThan(x => x.MinHumidityPct).WithMessage("Max humidity must be above min humidity.");
    }
}

public sealed class UpdateRoomRequestValidator : RoomRequestValidator<UpdateRoomRequest>
{
}

public sealed class ChangeRoomStatusRequestValidator : AbstractValidator<ChangeRoomStatusRequest>
{
    public ChangeRoomStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(300);
    }
}

/// <summary>Checks a new requirement. "Not in the past" is checked by the service (it knows the clock).</summary>
public sealed class CreateRequirementRequestValidator : AbstractValidator<CreateRequirementRequest>
{
    public CreateRequirementRequestValidator()
    {
        RuleFor(x => x.MinTempC).InclusiveBetween(-60m, 60m);
        RuleFor(x => x.MaxTempC).InclusiveBetween(-60m, 60m)
            .GreaterThan(x => x.MinTempC).WithMessage("Max temperature must be above min temperature.");
        RuleFor(x => x.MinHumidityPct).InclusiveBetween(0m, 100m);
        RuleFor(x => x.MaxHumidityPct).InclusiveBetween(0m, 100m)
            .GreaterThan(x => x.MinHumidityPct).WithMessage("Max humidity must be above min humidity.");
    }
}

/// <summary>Only valid enum values in the list filter.</summary>
public sealed class RoomQueryValidator : AbstractValidator<RoomQuery>
{
    public RoomQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum().When(x => x.Status is not null);
        RuleFor(x => x.Search).MaximumLength(100);
    }
}
