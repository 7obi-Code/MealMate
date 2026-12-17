
using APIClient;
using LobbyLink.Website.OpenIDConnect;
using BusinessLogic.Interfaces;
using BusinessLogic.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();
builder.Services.AddScoped<IFPickupTimeService, PickupTimeService>();

// Configure for OpenID
OpenIDConnectUtils oidcConfig = new();
oidcConfig.ConfigureBuild(builder);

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
        var internalHostPort = builder.Configuration["API_INTERNAL_HOSTPORT"];
        if (!string.IsNullOrWhiteSpace(internalHostPort))
        {
            baseUrl = $"http://{internalHostPort}/api/v1/";
        }
    }

    if (string.IsNullOrWhiteSpace(baseUrl))
    {
        throw new InvalidOperationException(
            "API base URL mangler. Sæt ApiSettings:BaseUrl eller API_INTERNAL_HOSTPORT.");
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

// Configure for OpenID
oidcConfig.ConfigureApp(app);
app.MapGet("/healthz", () => Results.Ok("healthy")).AllowAnonymous();

app.Run();
