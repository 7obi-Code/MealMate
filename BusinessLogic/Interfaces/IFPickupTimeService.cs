using DataAccess.Model;

namespace BusinessLogic.Interfaces
{
    public interface IFPickupTimeService
    {
        DateTime CalculateEstimatedReadyTime(
            Order order,
            KitchenStation station);

        int CalculateQuantityToAssign(
            KitchenStation station,
            StationCapacitySlot slot,
            int requestedQuantity);

        Dictionary<DateTime, int> CalculateSlotAssignment(
            KitchenStation station,
            int requestedQuantity,
            DateTime? earliestStartTime = null,
            DateTime? latestEndTime = null);

        List<DateTime> CalculateAvailablePickupTimes(
            Order order,
            KitchenStation station,
            int windowHours = 8,
            int intervalMinutes = 10);
    }
}