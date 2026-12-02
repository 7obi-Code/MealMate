using DataAccess.Model;
using System.Collections.Generic;

namespace DataAccess.Interfaces
{
    public interface IFKitchenStationDao
    {
        List<KitchenStation> GetKitchenStationsByRestaurantId(int restaurantId);
    }
}