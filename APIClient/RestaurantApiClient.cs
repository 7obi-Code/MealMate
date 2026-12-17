
using DataAccess.Model;
using DataAccess.DTOs;
using RestSharp;
using System.Collections.Generic;
using Contracts.Requests;
using Contracts.Responses;

namespace APIClient
{
    public class RestaurantApiClient(string restUrl, string? managerApiKey = null)
    {
        private readonly RestClient _client = new RestClient(restUrl);

        private void AddManagerApiKey(RestRequest request)
        {
            if (!string.IsNullOrWhiteSpace(managerApiKey))
                request.AddHeader("X-Manager-Api-Key", managerApiKey);
        }

        public List<Restaurant> GetAllRestaurants()
        {
            var request = new RestRequest("", Method.Get);

            var response = _client.Execute<List<Restaurant>>(request);

            if (response.IsSuccessful && response.Data != null)
            {
                return response.Data;
            }

            return new List<Restaurant>();
        }

        public Restaurant? GetRestaurantMenuById(int restaurantId)
        {
            var request = new RestRequest($"{restaurantId}", Method.Get);

            var response = _client.Execute<Restaurant>(request);

            if (response.IsSuccessful && response.Data != null)
            {
                return response.Data;
            }

            return null;
        }
        public bool UpdateOnlineSales(int restaurantId, bool isAcceptingOrders)
        {
            var request = new RestRequest(
                $"{restaurantId}/OnlineSales",
                Method.Put
            );

            AddManagerApiKey(request);

            request.AddParameter(
                "application/json",
                isAcceptingOrders.ToString().ToLower(),
                ParameterType.RequestBody
            );

            var response = _client.Execute(request);

            return response.IsSuccessful;
        }
        public List<KitchenStation> GetKitchenStationsByRestaurantId(int restaurantId)
        {
            var request = new RestRequest(
                $"{restaurantId}/KitchenStations",
                Method.Get
            );

            var response = _client.Execute<List<KitchenStation>>(request);

            if (response.IsSuccessful && response.Data != null)
            {
                return response.Data;
            }

            return new List<KitchenStation>();
        }
        public CalculatePickupTimesResponse? CalculatePickupTimes(CalculatePickupTimesRequest pickupRequest)
        {
            var request = new RestRequest("PickupTimes", Method.Post);

            request.AddJsonBody(pickupRequest);

            var response =
                _client.Execute<CalculatePickupTimesResponse>(request);

            if (response.IsSuccessful && response.Data != null)
            {
                return response.Data;
            }

            return null;
        }
    }
}
