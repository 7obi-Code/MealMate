using System;
using System.Collections.Generic;
using System.Text;
using DataAccess.DTOs;
using RestSharp;

namespace APIClient;

public class FoodCategoryApiClient(string categoryUrl, string? managerApiKey = null)
{
    private readonly RestClient _client = new(categoryUrl);

    private void AddManagerApiKey(RestRequest request)
    {
        if (!string.IsNullOrWhiteSpace(managerApiKey))
            request.AddHeader("X-Manager-Api-Key", managerApiKey);
    }

    public bool CreateCategory(CreateFoodCategoryRequest request)
    {
        var restRequest = new RestRequest("", Method.Post);
        AddManagerApiKey(restRequest);
        restRequest.AddJsonBody(request);

        var response = _client.Execute<int>(restRequest);
        return response.IsSuccessful;
    }

    public bool UpdateCategory(
    int categoryId,
    CreateFoodCategoryRequest request)
    {
        var apiRequest = new RestRequest(
            $"{categoryId}",
            Method.Put
        );
        AddManagerApiKey(apiRequest);

        apiRequest.AddJsonBody(request);

        var response = _client.Execute(apiRequest);

        return response.IsSuccessful;
    }

    public bool DeleteCategory(int categoryId)
    {
        var request = new RestRequest(
            $"{categoryId}",
            Method.Delete
        );
        AddManagerApiKey(request);

        var response = _client.Execute(request);

        return response.IsSuccessful;
    }
}

