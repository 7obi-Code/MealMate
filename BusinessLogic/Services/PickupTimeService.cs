using BusinessLogic.Interfaces;
using DataAccess.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace BusinessLogic.Services
{
    public class PickupTimeService : IFPickupTimeService
    {
        // Beregn, hvornår hele ordren tidligst kan være klar
        public DateTime CalculateEstimatedReadyTime(
            Order order,
            List<KitchenStation> stations)
        {
            ArgumentNullException.ThrowIfNull(order);
            ArgumentNullException.ThrowIfNull(stations);

            var stationGroups = GetStationGroups(order);

            DateTime latestReadyTime = order.CreatedAt;

            foreach (var stationGroup in stationGroups)
            {
                var station = stations.FirstOrDefault(
                    station => station.KitchenStationId == stationGroup.Key);

                if (station == null)
                {
                    throw new InvalidOperationException(
                        "Den tilhørende køkkenstation findes ikke.");
                }

                int totalQuantity = stationGroup.Sum(
                    line => line.Quantity);

                // Fordel madvarerne fremad fra bestillingstidspunktet
                var assignment = CalculateSlotAssignment(
                    station,
                    totalQuantity,
                    order.CreatedAt);

                // Find køkkenstationens sidste produktionsinterval
                DateTime stationReadyTime = assignment.Keys
                    .Max()
                    .AddMinutes(station.IntervalMinutes);

                // Hele ordren er først klar, når alle stationer er færdige
                if (stationReadyTime > latestReadyTime)
                {
                    latestReadyTime = stationReadyTime;
                }
            }

            return latestReadyTime;
        }

        // Beregn, hvor meget kapacitet der kan tildeles et timeslot
        public int CalculateQuantityToAssign(
            KitchenStation station,
            StationCapacitySlot slot,
            int requestedQuantity)
        {
            int availableCapacity = slot.GetAvailableCapacity(station);

            return Math.Min(requestedQuantity, availableCapacity);
        }

        // Fordel madvarerne over køkkenstationens timeslots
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

            // Find timeslots inden for det relevante tidsrum
            var availableSlots = station.CapacitySlots
                .Where(slot =>
                    (!earliestStartTime.HasValue ||
                     slot.StartTime >= earliestStartTime.Value)
                    &&
                    (!latestEndTime.HasValue ||
                     slot.StartTime.AddMinutes(station.IntervalMinutes)
                        <= latestEndTime.Value));

            // Onlineordrer planlægges baglæns fra afhentningstidspunktet.
            // Fysiske ordrer planlægges fremad fra bestillingstidspunktet.
            var orderedSlots = latestEndTime.HasValue
                ? availableSlots.OrderByDescending(slot => slot.StartTime)
                : availableSlots.OrderBy(slot => slot.StartTime);

            foreach (var slot in orderedSlots)
            {
                if (remainingQuantity <= 0)
                {
                    break;
                }

                int quantityToAssign = CalculateQuantityToAssign(
                    station,
                    slot,
                    remainingQuantity);

                if (quantityToAssign <= 0)
                {
                    continue;
                }

                assignment.Add(
                    slot.StartTime,
                    quantityToAssign);

                remainingQuantity -= quantityToAssign;
            }

            // Kontroller, at hele kapacitetsbehovet er dækket
            if (remainingQuantity > 0)
            {
                throw new InvalidOperationException(
                    "Der er ikke nok ledig køkkenkapacitet.");
            }

            // Ved onlineordrer skal sidste produktionsinterval
            // slutte ved det valgte afhentningstidspunkt
            if (latestEndTime.HasValue)
            {
                DateTime actualEndTime = assignment.Keys
                    .Max()
                    .AddMinutes(station.IntervalMinutes);

                if (actualEndTime != latestEndTime.Value)
                {
                    throw new InvalidOperationException(
                        "Der er ikke tilstrækkelig kapacitet ved det valgte afhentningstidspunkt.");
                }
            }

            return assignment;
        }

        // Beregn mulige afhentningstidspunkter for hele ordren
        public List<DateTime> CalculateAvailablePickupTimes(
    Order order,
    List<KitchenStation> stations)
        {
            const int windowHours = 8;
            const int intervalMinutes = 15;
            ArgumentNullException.ThrowIfNull(order);
            ArgumentNullException.ThrowIfNull(stations);

            if (intervalMinutes <= 0 || windowHours < 0)
            {
                throw new ArgumentException(
                    "Ugyldigt tidsinterval.");
            }

            var stationGroups = GetStationGroups(order);

            DateTime earliestReadyTime =
                CalculateEstimatedReadyTime(order, stations);

            // Afrund til næste afhentningsinterval
            long intervalTicks =
                TimeSpan.FromMinutes(intervalMinutes).Ticks;

            long remainder =
                earliestReadyTime.Ticks % intervalTicks;

            DateTime firstPickupTime = remainder == 0
                ? earliestReadyTime
                : earliestReadyTime.AddTicks(
                    intervalTicks - remainder);

            DateTime endTime =
                firstPickupTime.AddHours(windowHours);

            var pickupTimes = new List<DateTime>();

            // Undersøg hvert muligt afhentningstidspunkt
            for (DateTime time = firstPickupTime;
                 time <= endTime;
                 time = time.AddMinutes(intervalMinutes))
            {
                bool hasCapacity = true;

                // Alle relevante køkkenstationer skal have kapacitet
                foreach (var stationGroup in stationGroups)
                {
                    var station = stations.FirstOrDefault(
                        station => station.KitchenStationId
                            == stationGroup.Key);

                    if (station == null)
                    {
                        throw new InvalidOperationException(
                            "Den tilhørende køkkenstation findes ikke.");
                    }

                    int totalQuantity = stationGroup.Sum(
                        line => line.Quantity);

                    try
                    {
                        // Kontroller kapaciteten baglæns
                        // fra det ønskede afhentningstidspunkt
                        CalculateSlotAssignment(
                            station,
                            totalQuantity,
                            order.CreatedAt,
                            time);
                    }
                    catch (InvalidOperationException)
                    {
                        hasCapacity = false;
                        break;
                    }
                }

                // Tilføj kun tidspunktet, hvis alle stationer har kapacitet
                if (hasCapacity)
                {
                    pickupTimes.Add(time);
                }
            }

            return pickupTimes;
        }

        // Gruppér ordrelinjer efter deres tilhørende køkkenstation
        private List<IGrouping<int, OrderLine>> GetStationGroups(
            Order order)
        {
            if (order.OrderLines == null || !order.OrderLines.Any())
            {
                throw new InvalidOperationException(
                    "Ordren indeholder ingen ordrelinjer.");
            }

            if (order.OrderLines.Any(line =>
                line == null ||
                line.Quantity <= 0 ||
                line.FoodItem == null ||
                !line.FoodItem.KitchenStationId.HasValue))
            {
                throw new InvalidOperationException(
                    "Ordren indeholder ugyldige madvarer, antal eller køkkenstationer.");
            }

            return order.OrderLines
                .GroupBy(line => line.FoodItem.KitchenStationId.Value)
                .ToList();
        }
    }
}