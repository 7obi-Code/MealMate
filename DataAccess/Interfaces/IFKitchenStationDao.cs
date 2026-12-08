using DataAccess.Model;
using System.Collections.Generic;
using System.Data;

namespace DataAccess.Interfaces
{
    public interface IFKitchenStationDao
    {
        List<KitchenStation> GetKitchenStationsByRestaurantId(
            int restaurantId);

        bool ReserveCapacity(
            int slotId,
            int quantity,
            IDbConnection connection,
            IDbTransaction transaction);
    }
}