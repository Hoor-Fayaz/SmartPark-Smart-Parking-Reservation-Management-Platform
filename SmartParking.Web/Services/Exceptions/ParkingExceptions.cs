namespace SmartParking.Web.Services.Exceptions;

public class ParkingDomainException : Exception
{
    public ParkingDomainException(string message) : base(message) { }
}

public class InvalidTimeRangeException : ParkingDomainException
{
    public InvalidTimeRangeException(string message) : base(message) { }
}

public class SpaceUnavailableException : ParkingDomainException
{
    public SpaceUnavailableException(string message) : base(message) { }
}

public class PricingRuleNotFoundException : ParkingDomainException
{
    public PricingRuleNotFoundException(string message) : base(message) { }
}

public class PaymentSimulationException : ParkingDomainException
{
    public PaymentSimulationException(string message) : base(message) { }
}
