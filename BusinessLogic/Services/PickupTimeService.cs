
using DataAccess.Model;
using BusinessLogic.Interfaces;

namespace BusinessLogic.Services
{
    public class PickupTimeService : IFPickupTimeService
    {
        public DateTime CalculateEstimatedReadyTime(
            Order order,
            List<KitchenStation> stations)
        {
            if (order == null)
                throw new ArgumentNullException(nameof(order));

            if (stations == null || !stations.Any())
                throw new InvalidOperationException(
                    "Restauranten har ingen køkkenstationer.");

            if (order.OrderLines == null || !order.OrderLines.Any())
                throw new InvalidOperationException(
                    "Ordren indeholder ingen ordrelinjer.");

            DateTime latestReadyTime = order.CreatedAt;

            // Hver ret skal behandles på den station, den er tilknyttet.
            var stationGroups = order.OrderLines
                .GroupBy(line => line.FoodItem.KitchenStationId);

            foreach (var group in stationGroups)
            {
                if (!group.Key.HasValue)
                    throw new InvalidOperationException(
                        "En ret mangler tilknytning til en køkkenstation.");

                var station = stations.FirstOrDefault(
                    s => s.KitchenStationId == group.Key.Value);

                if (station == null)
                    throw new InvalidOperationException(
                        $"Køkkenstation {group.Key.Value} blev ikke fundet.");

                int totalQuantity = group.Sum(line => line.Quantity);

                int longestPreparationTime = group.Max(
                    line => line.FoodItem.PreparationMinutes);

                var assignment = CalculateSlotAssignment(
                    station,
                    totalQuantity,
                    order.CreatedAt);

                DateTime lastAssignedSlot = assignment.Keys.Max();

                DateTime capacityReadyTime =
                    lastAssignedSlot.AddMinutes(station.IntervalMinutes);

                DateTime preparationReadyTime =
                    order.CreatedAt.AddMinutes(longestPreparationTime);

                DateTime stationReadyTime =
                    capacityReadyTime > preparationReadyTime
                        ? capacityReadyTime
                        : preparationReadyTime;

                if (stationReadyTime > latestReadyTime)
                    latestReadyTime = stationReadyTime;
            }

            return latestReadyTime;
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
                .Where(slot =>
                    !earliestStartTime.HasValue ||
                    slot.StartTime >= earliestStartTime.Value)
                .OrderBy(slot => slot.StartTime);

            foreach (var slot in availableSlots)
            {
                if (remainingQuantity <= 0)
                    break;

                int quantityToAssign = CalculateQuantityToAssign(
                    station,
                    slot,
                    remainingQuantity);

                if (quantityToAssign <= 0)
                    continue;

                assignment[slot.StartTime] = quantityToAssign;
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
            List<KitchenStation> stations,
            int windowHours = 8,
            int intervalMinutes = 10)
        {
            DateTime earliestReadyTime =
                CalculateEstimatedReadyTime(order, stations);

            int remainder = earliestReadyTime.Minute % intervalMinutes;

            int minutesToRoundUp =
                remainder == 0 ? 0 : intervalMinutes - remainder;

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