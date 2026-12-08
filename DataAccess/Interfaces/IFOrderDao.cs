using DataAccess.Model;
using DataAccess.DTOs;
using System.Collections.Generic;

namespace DataAccess.Interfaces
{
    public interface IFOrderDao
    {
        int CreateOrder(
            Order order,
            Customer? customer,
            Dictionary<int, int> capacityReservations);

        List<FoodItemSalesDto> GetFoodItemSalesByRestaurantId(int restaurantId);

        List<ActiveOrderDto> GetActiveOrdersByRestaurantId(int restaurantId);
    }
}