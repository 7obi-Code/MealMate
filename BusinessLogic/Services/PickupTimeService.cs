using DataAccess.Model;
using BusinessLogic.Interfaces;

namespace BusinessLogic.Services
{
    public class PickupTimeService : IFPickupTimeService
    {
        public DateTime CalculateEstimatedReadyTime(
            Order order,
            KitchenStation station)
        {
            ArgumentNullException.ThrowIfNull(order);
            ArgumentNullException.ThrowIfNull(station);

            if (order.OrderLines == null || !order.OrderLines.Any())
            {
                throw new InvalidOperationException(
                    "Ordren indeholder ingen ordrelinjer.");
            }

            int totalQuantity = order.OrderLines
                .Sum(line => line.Quantity);

            int longestPreparationTime = order.OrderLines
                .Max(line => line.FoodItem.PreparationMinutes);

            var assignment = CalculateSlotAssignment(
                station,
                totalQuantity,
                order.CreatedAt);

            DateTime lastAssignedSlot = assignment.Keys.Max();

            DateTime capacityReadyTime = lastAssignedSlot
                .AddMinutes(station.IntervalMinutes);

            DateTime preparationReadyTime = order.CreatedAt
                .AddMinutes(longestPreparationTime);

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
            DateTime? earliestStartTime = null,
            DateTime? latestEndTime = null)
        {
            ArgumentNullException.ThrowIfNull(station);

            if (requestedQuantity <= 0)
            {
                throw new ArgumentException(
                    "Kapacitetsbehovet skal være større end 0.");
            }

            if (station.IntervalMinutes <= 0)
            {
                throw new InvalidOperationException(
                    "Køkkenstationens interval er ugyldigt.");
            }

            var assignment = new Dictionary<DateTime, int>();

            int remainingQuantity = requestedQuantity;

            // Find relevante timeslots
            var availableSlots = station.CapacitySlots
                .Where(slot =>
                    (!earliestStartTime.HasValue ||
                     slot.StartTime >= earliestStartTime.Value)
                    &&
                    (!latestEndTime.HasValue ||
                     slot.StartTime.AddMinutes(station.IntervalMinutes)
                        <= latestEndTime.Value));

            // Onlineordre: fordel baglæns fra afhentningstidspunktet
            // Fysisk ordre: fordel fremad fra bestillingstidspunktet
            var orderedSlots = latestEndTime.HasValue
                ? availableSlots.OrderByDescending(slot => slot.StartTime)
                : availableSlots.OrderBy(slot => slot.StartTime);

            foreach (var capacitySlot in orderedSlots)
            {
                if (remainingQuantity <= 0)
                {
                    break;
                }

                int quantityToAssign = CalculateQuantityToAssign(
                    station,
                    capacitySlot,
                    remainingQuantity);

                if (quantityToAssign <= 0)
                {
                    continue;
                }

                assignment.Add(
                    capacitySlot.StartTime,
                    quantityToAssign);

                remainingQuantity -= quantityToAssign;
            }

            if (remainingQuantity > 0)
            {
                throw new InvalidOperationException(
                    "Der er ikke nok ledig køkkenkapacitet.");
            }

            // Ved onlineordrer skal sidste produktionsinterval
            // slutte ved det ønskede afhentningstidspunkt
            if (latestEndTime.HasValue)
            {
                DateTime actualEndTime = assignment.Keys.Max()
                    .AddMinutes(station.IntervalMinutes);

                if (actualEndTime != latestEndTime.Value)
                {
                    throw new InvalidOperationException(
                        "Der er ikke tilstrækkelig kapacitet ved det valgte afhentningstidspunkt.");
                }
            }

            return assignment;
        }

        public List<DateTime> CalculateAvailablePickupTimes(
            Order order,
            KitchenStation station,
            int windowHours = 8,
            int intervalMinutes = 10)
        {
            if (intervalMinutes <= 0 || windowHours < 0)
            {
                throw new ArgumentException(
                    "Ugyldigt tidsinterval.");
            }

            DateTime earliestReadyTime =
                CalculateEstimatedReadyTime(order, station);

            long intervalTicks =
                TimeSpan.FromMinutes(intervalMinutes).Ticks;

            long remainder =
                earliestReadyTime.Ticks % intervalTicks;

            DateTime firstPickupTime = remainder == 0
                ? earliestReadyTime
                : earliestReadyTime.AddTicks(
                    intervalTicks - remainder);

            var pickupTimes = new List<DateTime>();

            DateTime endTime =
                firstPickupTime.AddHours(windowHours);

            int totalQuantity = order.OrderLines
                .Sum(line => line.Quantity);

            for (DateTime time = firstPickupTime;
                 time <= endTime;
                 time = time.AddMinutes(intervalMinutes))
            {
                try
                {
                    // Kontroller kapaciteten for hvert afhentningstidspunkt
                    CalculateSlotAssignment(
                        station,
                        totalQuantity,
                        order.CreatedAt,
                        time);

                    pickupTimes.Add(time);
                }
                catch (InvalidOperationException)
                {
                    // Tidspunktet tilbydes ikke, hvis kapaciteten mangler
                }
            }

            return pickupTimes;
        }
    }
}