<<<<<<< Updated upstream
﻿
using System;
=======
﻿using System;
>>>>>>> Stashed changes
using System.Collections.Generic;
using System.Linq;
using BusinessLogic.Interfaces;
using DataAccess.Model;

namespace BusinessLogic.Services
{
    // Handles the business logic for calculating pickup times
    // and assigning food items to available kitchen time slots.
    public class PickupTimeService : IFPickupTimeService
    {
<<<<<<< Updated upstream
        // Calculates when an order is expected to be ready.
        public DateTime CalculateEstimatedReadyTime(Order order)
        {
            // TODO: Calculate the estimated pickup time based on
            // kitchen station capacity and available time slots.
            throw new NotImplementedException();
        }

        // Calculates how many food items can be assigned
        // to a specific kitchen station time slot.
=======
        public DateTime CalculateEstimatedReadyTime(
            Order order,
            KitchenStation station)
        {
            if (order == null)
                throw new ArgumentNullException(nameof(order));

            if (station == null)
                throw new ArgumentNullException(nameof(station));

            if (order.OrderLines == null || !order.OrderLines.Any())
                throw new InvalidOperationException(
                    "Ordren indeholder ingen ordrelinjer.");

            int totalQuantity = order.OrderLines.Sum(line => line.Quantity);

            int longestPreparationTime = order.OrderLines
                .Max(line => line.FoodItem.PreparationMinutes);

            var assignment = CalculateSlotAssignment(
                station,
                totalQuantity,
                order.CreatedAt);

            if (!assignment.Any())
                throw new InvalidOperationException(
                    "Der er ikke nok køkkenkapacitet til ordren.");

            DateTime lastAssignedSlot = assignment.Keys.Max();

            DateTime capacityReadyTime = lastAssignedSlot.AddMinutes(
                station.IntervalMinutes);

            DateTime preparationReadyTime = order.CreatedAt.AddMinutes(
                longestPreparationTime);

            return capacityReadyTime > preparationReadyTime
                ? capacityReadyTime
                : preparationReadyTime;
        }

>>>>>>> Stashed changes
        public int CalculateQuantityToAssign(
            KitchenStation station,
            StationCapacitySlot slot,
            int requestedQuantity)
        {
<<<<<<< Updated upstream
            // Get the remaining capacity in the current time slot.
=======
>>>>>>> Stashed changes
            int availableCapacity = slot.GetAvailableCapacity(station);

            // Return the smallest value to ensure that we do not
            // assign more items than requested or available.
            return Math.Min(requestedQuantity, availableCapacity);
        }

<<<<<<< Updated upstream
        // Calculates how food items can be assigned
        // across the available time slots of a kitchen station.
=======
>>>>>>> Stashed changes
        public Dictionary<DateTime, int> CalculateSlotAssignment(
            KitchenStation station,
            int requestedQuantity)
        {
<<<<<<< Updated upstream
            // Stores the quantity of food items assigned to each time slot.
=======
>>>>>>> Stashed changes
            var assignment = new Dictionary<DateTime, int>();

            // Tracks how many food items still need to be assigned.
            int remainingQuantity = requestedQuantity;

<<<<<<< Updated upstream
            // Process the time slots in chronological order.
            foreach (var slot in station.CapacitySlots.OrderBy(s => s.StartTime))
=======
            foreach (var slot in station.CapacitySlots
                         .Where(s => !earliestStartTime.HasValue ||
                                     s.StartTime >= earliestStartTime.Value)
                         .OrderBy(s => s.StartTime))
>>>>>>> Stashed changes
            {
                // Stop when all requested food items have been assigned.
                if (remainingQuantity <= 0)
                    break;

                // Calculate how many items can be assigned to this slot.
                int quantityToAssign = CalculateQuantityToAssign(
                    station,
                    slot,
                    remainingQuantity
                );

                // Skip this slot if no capacity is available.
                if (quantityToAssign == 0)
                    continue;

                // Store the quantity assigned to this time slot.
                assignment[slot.StartTime] = quantityToAssign;
<<<<<<< Updated upstream

                // Subtract the assigned quantity from the remaining items.
                remainingQuantity -= quantityToAssign;
            }

            // Return the calculated assignment across existing time slots.
            return assignment;
        }
=======
                remainingQuantity -= quantityToAssign;
            }

            if (remainingQuantity > 0)
            {
                throw new InvalidOperationException(
                    "Der er ikke nok ledig køkkenkapacitet til ordren.");
            }

            return assignment;
        }

        public List<DateTime> CalculateAvailablePickupTimes(
            Order order,
            KitchenStation station,
            int windowHours = 8,
            int intervalMinutes = 10)
        {
            if (windowHours <= 0)
                throw new ArgumentOutOfRangeException(nameof(windowHours));

            if (intervalMinutes <= 0)
                throw new ArgumentOutOfRangeException(nameof(intervalMinutes));

            DateTime earliestReadyTime = CalculateEstimatedReadyTime(
                order,
                station);

            // Rund op til næste interval på eksempelvis 10 minutter.
            long intervalTicks = TimeSpan
                .FromMinutes(intervalMinutes)
                .Ticks;

            long roundedTicks =
                ((earliestReadyTime.Ticks + intervalTicks - 1)
                 / intervalTicks) * intervalTicks;

            DateTime firstPickupTime = new DateTime(
                roundedTicks,
                earliestReadyTime.Kind);

            var pickupTimes = new List<DateTime>();

            DateTime endTime = firstPickupTime.AddHours(windowHours);

            for (DateTime time = firstPickupTime;
                 time < endTime;
                 time = time.AddMinutes(intervalMinutes))
            {
                pickupTimes.Add(time);
            }

            return pickupTimes;
        }
>>>>>>> Stashed changes
    }
}