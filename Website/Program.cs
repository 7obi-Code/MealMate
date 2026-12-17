
using APIClient;
using LobbyLink.Website.Authentication;
using BusinessLogic.Interfaces;
using BusinessLogic.Services;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("manager-login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});
builder.Services.AddScoped<IFPickupTimeService, PickupTimeService>();

ManagerAuthUtils managerAuth = new();
managerAuth.ConfigureBuild(builder);

var managerApiKey = builder.Configuration["ManagerApiKey"];

string ApiUrl(string setting, string endpoint)
{
    var configuredUrl = builder.Configuration[$"ApiSettings:{setting}Url"];
    if (!string.IsNullOrWhiteSpace(configuredUrl))
    {
        return configuredUrl;
    }

    var baseUrl = builder.Configuration["ApiSettings:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl))
    {
        var publicApiUrl = builder.Configuration["API_PUBLIC_URL"];
        if (!string.IsNullOrWhiteSpace(publicApiUrl))
        {
            baseUrl = $"{publicApiUrl.TrimEnd('/')}/api/v1/";
        }
    }

    if (string.IsNullOrWhiteSpace(baseUrl))
    {
        throw new InvalidOperationException(
            "API base URL mangler. Sæt ApiSettings:BaseUrl eller API_PUBLIC_URL.");
    }

    return new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), endpoint).ToString();
}

builder.Services.AddScoped<RestaurantApiClient>(_ =>
    new RestaurantApiClient(ApiUrl("Restaurant", "Restaurants/"), managerApiKey));
builder.Services.AddScoped<CustomerApiClient>(_ =>
    new CustomerApiClient(ApiUrl("Customer", "Customers/")));
builder.Services.AddScoped<FoodItemApiClient>(_ =>
    new FoodItemApiClient(ApiUrl("FoodItem", "FoodItems/"), managerApiKey));
builder.Services.AddScoped<FoodCategoryApiClient>(_ =>
    new FoodCategoryApiClient(ApiUrl("FoodCategory", "FoodCategories/"), managerApiKey));
builder.Services.AddScoped<OrderApiClient>(_ =>
    new OrderApiClient(ApiUrl("Order", "Orders/"), managerApiKey));

var app = builder.Build();

managerAuth.ConfigureApp(app);
app.MapGet("/healthz", () => Results.Ok("healthy")).AllowAnonymous();

app.Run();
