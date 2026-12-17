
using Contracts.Requests;
using Contracts.Responses;
using DataAccess.DTOs;
using RestSharp;
using System;
using System.Collections.Generic;
using System.Net;
using System.Text.Json;

namespace APIClient
{
    public class OrderApiClient(string restUrl, string? managerApiKey = null)
    {
        private readonly RestClient _client = new(restUrl);

        private void AddManagerApiKey(RestRequest request)
        {
            if (!string.IsNullOrWhiteSpace(managerApiKey))
                request.AddHeader("X-Manager-Api-Key", managerApiKey);
        }

        public CreateOrderResponse CreateOrder(
            CreateOrderRequest order)
        {
            // Create POST request.
            var request = new RestRequest("", Method.Post);

            // Add order and customer information as JSON.
            request.AddJsonBody(order);

            // Send request to the REST API.
            var response = _client.Execute<CreateOrderResponse>(request);

            // Handle validation errors.
            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                string message = "Ordren indeholder ugyldige oplysninger.";

                if (!string.IsNullOrWhiteSpace(response.Content))
                {
                    using var json = JsonDocument.Parse(response.Content);

                    if (json.RootElement.TryGetProperty(
                        "message", out var errorMessage))
                    {
                        message = errorMessage.GetString() ?? message;
                    }
                }

                throw new ArgumentException(message);
            }

            // Handle technical errors.
            if (!response.IsSuccessful || response.Data == null)
            {
                throw new InvalidOperationException(
                    "Ordren kunne ikke oprettes.");
            }

            // Return the response containing OrderId.
            return response.Data;
        }

        public List<FoodItemSalesDto> GetFoodItemSales(int restaurantId)
        {
            var request = new RestRequest(
                $"{restaurantId}/FoodItemSales",
                Method.Get);
            AddManagerApiKey(request);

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
            AddManagerApiKey(request);

            var response = _client.Execute<List<ActiveOrderDto>>(request);

            if (response.IsSuccessful && response.Data != null)
                return response.Data;

            return new List<ActiveOrderDto>();
        }
    }
}
