namespace Contracts.Responses;

public class CalculatePickupTimesResponse
{
    public int EstimatedWaitMinutes { get; set; }

    public List<DateTime> AvailablePickupTimes { get; set; } = new();
}