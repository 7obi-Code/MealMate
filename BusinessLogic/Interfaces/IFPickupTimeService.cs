using DataAccess.Model;
using System;
using System.Collections.Generic;

namespace BusinessLogic.Interfaces
{
    public interface IFPickupTimeService
    {
        DateTime CalculateEstimatedReadyTime(
            Order order,
            List<KitchenStation> stations);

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
            List<KitchenStation> stations);
    }
}