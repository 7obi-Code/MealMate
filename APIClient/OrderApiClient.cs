using System;
using System.Collections.Generic;
using System.Text;
using DataAccess.DTOs;
using RestSharp;

namespace APIClient;

public class OrderApiClient(string restUrl)
{
    private readonly RestClient _client = new RestClient(restUrl);

    public List<FoodItemSalesDto> GetFoodItemSales(int restaurantId)
    {
        var request = new RestRequest(
            $"{restaurantId}/FoodItemSales",
            Method.Get);

        var response = _client.Execute<List<FoodItemSalesDto>>(request);

        if (response.IsSuccessful && response.Data != null)
            return response.Data;

        return new List<FoodItemSalesDto>();
    }

    public List<ActiveOrderDto> GetActiveOrders(int restaurantId)
    {
        var request = new RestRequest(
            $"{restaurantId}/Active",
            Method.Get);

        var response = _client.Execute<List<ActiveOrderDto>>(request);

        if (response.IsSuccessful && response.Data != null)
            return response.Data;

        return new List<ActiveOrderDto>();
    }
}
