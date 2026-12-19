using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;

namespace SmartParking.Web.Services.Strategies;

public interface IAllocationStrategy
{
    AllocationMode Mode { get; }
    ParkingSpace AllocateSpace(IEnumerable<ParkingSpace> availableSpaces, int? preferredSpaceId = null);
}

public class ManualAllocationStrategy : IAllocationStrategy
{
    public AllocationMode Mode => AllocationMode.Manual;

    public ParkingSpace AllocateSpace(IEnumerable<ParkingSpace> availableSpaces, int? preferredSpaceId = null)
    {
        if (!preferredSpaceId.HasValue)
        {
            throw new SpaceUnavailableException("A specific parking space must be selected for manual allocation.");
        }

        var chosen = availableSpaces.FirstOrDefault(s => s.SpaceId == preferredSpaceId.Value);
        if (chosen == null)
        {
            throw new SpaceUnavailableException("The selected parking space is no longer available for the requested time slot.");
        }

        return chosen;
    }
}

public class AutomaticAllocationStrategy : IAllocationStrategy
{
    public AllocationMode Mode => AllocationMode.Automatic;

    public ParkingSpace AllocateSpace(IEnumerable<ParkingSpace> availableSpaces, int? preferredSpaceId = null)
    {
        var chosen = availableSpaces
            .OrderBy(s => s.ZoneId)
            .ThenBy(s => s.SpaceCode, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        if (chosen == null)
        {
            throw new SpaceUnavailableException("No compatible parking spaces are available for the requested time slot.");
        }

        return chosen;
    }
}
