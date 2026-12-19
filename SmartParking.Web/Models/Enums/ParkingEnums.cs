namespace SmartParking.Web.Models.Enums;

public enum VehicleType
{
    Car = 1,
    Motorcycle = 2,
    SUV = 3,
    Van = 4,
    EV = 5
}

public enum SpaceStatus
{
    Active = 1,
    Maintenance = 2,
    Inactive = 3
}

public enum ReservationStatus
{
    Pending = 1,
    Confirmed = 2,
    CheckedIn = 3,
    Completed = 4,
    Cancelled = 5,
    Expired = 6
}

public enum SessionStatus
{
    Active = 1,
    Completed = 2
}

public enum PaymentMethod
{
    Cash = 1,
    Card = 2,
    MobileWallet = 3,
    OnlineSimulated = 4
}

public enum PaymentStatus
{
    Pending = 1,
    Paid = 2,
    Failed = 3,
    Refunded = 4
}

public enum DiscountType
{
    Percentage = 1,
    FixedAmount = 2
}

public enum MaintenanceStatus
{
    Scheduled = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4
}

public enum AllocationMode
{
    Manual = 1,
    Automatic = 2
}

public enum PlateMatchStatus
{
    Matched = 1,
    Unmatched = 2,
    NeedsReview = 3
}

public enum GateCommand
{
    Open = 1,
    Close = 2
}

public enum GateEventResult
{
    Requested = 1,
    Opened = 2,
    Failed = 3,
    Rejected = 4
}

public static class AppRoles
{
    public const string Customer = "Customer";
    public const string Operator = "Operator";
    public const string Manager = "Manager";
    public const string SuperAdmin = "SuperAdmin";

    public static readonly string[] All = [Customer, Operator, Manager, SuperAdmin];
}
