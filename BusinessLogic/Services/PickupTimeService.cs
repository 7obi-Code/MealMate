
using DataAccess.Model;
using BusinessLogic.Interfaces;

namespace BusinessLogic.Services
{
    public class PickupTimeService : IFPickupTimeService
    {
        public DateTime CalculateEstimatedReadyTime(Order order, KitchenStation station)
        {
            if (order == null)
                throw new ArgumentNullException(nameof(order));

            if (station == null)
                throw new ArgumentNullException(nameof(station));

            if (order.OrderLines == null || !order.OrderLines.Any())
                throw new InvalidOperationException("Ordren indeholder ingen ordrelinjer.");

            int totalQuantity = order.OrderLines.Sum(line => line.Quantity);

            int longestPreparationTime = order.OrderLines
                .Max(line => line.FoodItem.PreparationMinutes);

            var assignment = CalculateSlotAssignment(
                station,
                totalQuantity,
                order.CreatedAt);

            if (!assignment.Any())
                throw new InvalidOperationException("Der er ingen ledig kapacitet.");

            DateTime lastAssignedSlot = assignment.Keys.Max();

            DateTime capacityReadyTime =
                lastAssignedSlot.AddMinutes(station.IntervalMinutes);

            DateTime preparationReadyTime =
                order.CreatedAt.AddMinutes(longestPreparationTime);

            return capacityReadyTime > preparationReadyTime
                ? capacityReadyTime
                : preparationReadyTime;
        }

        public int CalculateQuantityToAssign(
            KitchenStation station,
            StationCapacitySlot slot,
            int requestedQuantity)
        {
            int availableCapacity = slot.GetAvailableCapacity(station);

            return Math.Min(requestedQuantity, availableCapacity);
        }

        public Dictionary<DateTime, int> CalculateSlotAssignment(
            KitchenStation station,
            int requestedQuantity,
            DateTime? earliestStartTime = null)
        {
            var assignment = new Dictionary<DateTime, int>();

            int remainingQuantity = requestedQuantity;

            var availableSlots = station.CapacitySlots
                .Where(capacitySlot =>
                    !earliestStartTime.HasValue ||
                    capacitySlot.StartTime >= earliestStartTime.Value)
                .OrderBy(capacitySlot => capacitySlot.StartTime);

            foreach (var capacitySlot in availableSlots)
            {
                if (remainingQuantity <= 0)
                    break;

                int quantityToAssign = CalculateQuantityToAssign(
                    station,
                    capacitySlot,
                    remainingQuantity);

                if (quantityToAssign <= 0)
                    continue;

                assignment[capacitySlot.StartTime] = quantityToAssign;

                remainingQuantity -= quantityToAssign;
            }

            if (remainingQuantity > 0)
            {
                throw new InvalidOperationException(
                    "Der er ikke nok ledig kapacitet til ordren.");
            }

            return assignment;
        }

        public List<DateTime> CalculateAvailablePickupTimes(
            Order order,
            KitchenStation station,
            int windowHours = 8,
            int intervalMinutes = 10)
        {
            DateTime earliestReadyTime =
                CalculateEstimatedReadyTime(order, station);

            int minutesToRoundUp =
                intervalMinutes - (earliestReadyTime.Minute % intervalMinutes);

            if (minutesToRoundUp == intervalMinutes)
                minutesToRoundUp = 0;

            DateTime firstPickupTime = earliestReadyTime
                .AddMinutes(minutesToRoundUp)
                .AddSeconds(-earliestReadyTime.Second)
                .AddMilliseconds(-earliestReadyTime.Millisecond);

            var pickupTimes = new List<DateTime>();

            DateTime endTime = firstPickupTime.AddHours(windowHours);

            for (DateTime time = firstPickupTime;
                 time <= endTime;
                 time = time.AddMinutes(intervalMinutes))
            {
                pickupTimes.Add(time);
            }

            return pickupTimes;
        }
    }
}