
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

// Register RestaurantApiClient.
builder.Services.AddScoped<RestaurantApiClient>(_ =>
    new RestaurantApiClient(
        builder.Configuration["ApiSettings:RestaurantUrl"]
        ?? throw new InvalidOperationException(
            "RestaurantUrl mangler i appsettings.json")));

// Register CustomerApiClient.
builder.Services.AddScoped<CustomerApiClient>(_ =>
    new CustomerApiClient(
        builder.Configuration["ApiSettings:CustomerUrl"]
        ?? throw new InvalidOperationException(
            "CustomerUrl mangler i appsettings.json")));

// Register FoodItemApiClient.
builder.Services.AddScoped<FoodItemApiClient>(_ =>
    new FoodItemApiClient(
        builder.Configuration["ApiSettings:FoodItemUrl"]
        ?? throw new InvalidOperationException(
            "FoodItemUrl mangler i appsettings.json")));

// Register FoodCategoryApiClient.
builder.Services.AddScoped<FoodCategoryApiClient>(_ =>
    new FoodCategoryApiClient(
        builder.Configuration["ApiSettings:FoodCategoryUrl"]
        ?? throw new InvalidOperationException(
            "FoodCategoryUrl mangler i appsettings.json")));

// Register OrderApiClient.
builder.Services.AddScoped<OrderApiClient>(_ =>
    new OrderApiClient(
        builder.Configuration["ApiSettings:OrderUrl"]
        ?? throw new InvalidOperationException(
            "OrderUrl mangler i appsettings.json")));

var app = builder.Build();

// Configure for OpenID
oidcConfig.ConfigureApp(app);

app.Run();
