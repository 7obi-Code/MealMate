using System;
using System.Collections.Generic;
using System.Text;
using RestSharp;
using DataAccess.Model;

namespace APIClient
{
    public class CustomerApiClient(string restUrl)
    {
        private readonly RestClient _client = new RestClient(restUrl);


        // Sender en GET-request til API'et for at hente en kunde
        public Customer? GetCustomerById(int customerId)
        {
            var request = new RestRequest($"{customerId}", Method.Get);

            var response = _client.Execute<Customer>(request);

            if (response.IsSuccessful && response.Data != null)
            {
                return response.Data;
            }

            return null;
        }

        public PostalCode? GetPostalCodeByCode(string postalCode)
        {
            var request = new RestRequest(
                $"postalcode/{postalCode}", Method.Get);

            var response = _client.Execute<PostalCode>(request);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessful)
            {
                throw new Exception(
                    "Der opstod en fejl ved opslag af postnummer.");
            }

            return response.Data
                ?? throw new Exception(
                    "API'et returnerede ikke et postnummer.");
        }

    }
}
    
