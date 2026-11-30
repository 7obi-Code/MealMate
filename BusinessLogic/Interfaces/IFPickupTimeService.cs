<<<<<<< Updated upstream
﻿using DataAccess.Model;
using System;
using System.Collections.Generic;
using System.Text;
=======
﻿using System;
using System.Collections.Generic;
using DataAccess.Model;
>>>>>>> Stashed changes

namespace BusinessLogic.Interfaces
{
    public interface IFPickupTimeService
    {
<<<<<<< Updated upstream
        // Calculates when an order is estimated to be ready for pickup based on the restaurant's kitchen stations and their capacity.
        DateTime CalculateEstimatedReadyTime(Order order);
=======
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
            DateTime? earliestStartTime = null);

        List<DateTime> CalculateAvailablePickupTimes(
            Order order,
            KitchenStation station,
            int windowHours = 8,
            int intervalMinutes = 10);
>>>>>>> Stashed changes
    }
}