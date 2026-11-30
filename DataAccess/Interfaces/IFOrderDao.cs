using System;
using System.Collections.Generic;
using System.Text;
using DataAccess.DTOs;

namespace DataAccess.Interfaces;

public interface IFOrderDao
{
    List<FoodItemSalesDto> GetFoodItemSalesByRestaurantId(int restaurantId);
    List<ActiveOrderDto> GetActiveOrdersByRestaurantId(int restaurantId);
}