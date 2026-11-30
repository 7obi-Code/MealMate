
using APIClient;
using LobbyLink.Website.OpenIDConnect;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession();

// Configure for OpenID
OpenIDConnectUtils oidcConfig = new();
oidcConfig.ConfigureBuild(builder);

// Registrer RestaurantApiClient
builder.Services.AddScoped<RestaurantApiClient>(_ =>
    new RestaurantApiClient(
        builder.Configuration["ApiSettings:RestaurantUrl"]
        ?? throw new InvalidOperationException(
            "RestaurantUrl mangler i appsettings.json")));

// Registrer CustomerApiClient
builder.Services.AddScoped<CustomerApiClient>(_ =>
    new CustomerApiClient(
        builder.Configuration["ApiSettings:CustomerUrl"]
        ?? throw new InvalidOperationException(
            "CustomerUrl mangler i appsettings.json")));

// Register OrderApiClient.
builder.Services.AddScoped<OrderApiClient>(_ =>
    new OrderApiClient(
        builder.Configuration["ApiSettings:OrderUrl"]
        ?? throw new InvalidOperationException(
            "OrderUrl mangler i konfigurationen.")));

var app = builder.Build();

// Configure for OpenID
oidcConfig.ConfigureApp(app);

app.Run();
