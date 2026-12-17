using System.Security.Cryptography;
using System.Text;
using DataAccess.DAO;
using DataAccess.Interfaces;
using BusinessLogic.Interfaces;
using BusinessLogic.Services;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var connectionString = GetConnectionString(builder.Configuration);

builder.Services.AddScoped<IFKitchenStationDao>(_ =>
    new KitchenStationDao(connectionString));
builder.Services.AddScoped<IFFoodItemIngredientDao>(_ =>
    new FoodItemIngredientDao(connectionString));
builder.Services.AddScoped<IFFoodItemDao>(services =>
    new FoodItemDao(
        connectionString,
        services.GetRequiredService<IFFoodItemIngredientDao>()));
builder.Services.AddScoped<IFMenuDao>(services =>
    new MenuDao(
        connectionString,
        services.GetRequiredService<IFFoodItemDao>()));
builder.Services.AddScoped<IFRestaurantDao>(services =>
    new RestaurantDao(
        connectionString,
        services.GetRequiredService<IFMenuDao>()));
builder.Services.AddScoped<IFCustomerDao>(_ =>
    new CustomerDao(connectionString));
builder.Services.AddScoped<IFOrderDao>(services =>
    new OrderDao(
        connectionString,
        services.GetRequiredService<IFCustomerDao>(),
        services.GetRequiredService<IFKitchenStationDao>()));
builder.Services.AddScoped<IFOrderService>(services =>
    new OrderService(
        services.GetRequiredService<IFOrderDao>(),
        services.GetRequiredService<IFCustomerDao>(),
        services.GetRequiredService<IFRestaurantDao>(),
        services.GetRequiredService<IFKitchenStationDao>(),
        services.GetRequiredService<IFPickupTimeService>()));
builder.Services.AddScoped<IFFoodCategoryDao>(_ =>
    new FoodCategoryDao(connectionString));
builder.Services.AddScoped<IFPickupTimeService, PickupTimeService>();

builder.Services.AddSwaggerGen();
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/healthz", () => Results.Ok("healthy")).AllowAnonymous();

app.Use(async (context, next) =>
{
    if (RequiresManagerKey(context.Request))
    {
        var expected = app.Configuration["ManagerApiKey"];
        var supplied = context.Request.Headers["X-Manager-Api-Key"].ToString();
        var expectedBytes = Encoding.UTF8.GetBytes(expected ?? string.Empty);
        var suppliedBytes = Encoding.UTF8.GetBytes(supplied);

        if (expectedBytes.Length == 0 ||
            !CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }

    await next();
});

app.MapControllers();

if (app.Configuration.GetValue("InitializeDatabaseOnStartup", false))
{
    await InitializeDatabaseAsync(
        connectionString,
        app.Configuration.GetValue("SeedDemoData", false));
}

app.Run();

static string GetConnectionString(IConfiguration configuration)
{
    var configuredConnectionString =
        configuration.GetConnectionString("DefaultConnection");
    if (!string.IsNullOrWhiteSpace(configuredConnectionString))
    {
        return configuredConnectionString;
    }

    var databaseUrl = configuration["DATABASE_URL"];
    if (string.IsNullOrWhiteSpace(databaseUrl))
    {
        throw new InvalidOperationException(
            "Set ConnectionStrings:DefaultConnection or DATABASE_URL.");
    }

    var uri = new Uri(databaseUrl);
    if (uri.Scheme is not ("postgres" or "postgresql"))
    {
        throw new InvalidOperationException("DATABASE_URL must use PostgreSQL.");
    }

    var credentials = uri.UserInfo.Split(':', 2);
    var connection = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.IsDefaultPort ? 5432 : uri.Port,
        Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
        Username = Uri.UnescapeDataString(credentials[0]),
        Password = credentials.Length > 1
            ? Uri.UnescapeDataString(credentials[1])
            : string.Empty,
        SslMode = SslMode.Require,
        Timeout = 15,
        CommandTimeout = 30
    };
    connection["Search Path"] = "mealmate_v1";
    return connection.ConnectionString;
}

static bool RequiresManagerKey(HttpRequest request)
{
    var path = request.Path.Value ?? string.Empty;
    var method = request.Method;

    if (path.StartsWith("/api/v1/FoodItems", StringComparison.OrdinalIgnoreCase) &&
        method is "POST" or "PUT" or "DELETE")
        return true;

    if (path.StartsWith("/api/v1/FoodCategories", StringComparison.OrdinalIgnoreCase) &&
        method is "POST" or "PUT" or "DELETE")
        return true;

    if (method == "PUT" &&
        path.EndsWith("/OnlineSales", StringComparison.OrdinalIgnoreCase))
        return true;

    return method == "GET" &&
           path.StartsWith("/api/v1/Orders/", StringComparison.OrdinalIgnoreCase) &&
           (path.EndsWith("/FoodItemSales", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith("/Active", StringComparison.OrdinalIgnoreCase));
}

static async Task InitializeDatabaseAsync(string connectionString, bool seedDemoData)
{
    var sqlDirectory = Path.Combine(AppContext.BaseDirectory, "SqlScripts");
    var createTablesPath = Path.Combine(sqlDirectory, "CreateTables.txt");
    var testDataPath = Path.Combine(sqlDirectory, "TestData.txt");

    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync();

    await using (var lockCommand = new NpgsqlCommand(
        "SELECT pg_advisory_lock(71991642);", connection))
    {
        await lockCommand.ExecuteNonQueryAsync();
    }

    try
    {
        await using var schemaCommand = new NpgsqlCommand(
            "SELECT to_regclass('mealmate_v1.\"PostalCode\"') IS NOT NULL;",
            connection);
        var schemaExists = (bool)(await schemaCommand.ExecuteScalarAsync() ?? false);

        if (!schemaExists)
        {
            await ExecuteSqlFileAsync(connection, createTablesPath);
        }

        if (seedDemoData)
        {
            await using var dataCommand = new NpgsqlCommand(
                "SELECT EXISTS (SELECT 1 FROM mealmate_v1.\"Restaurant\");",
                connection);
            var hasRestaurants = (bool)(await dataCommand.ExecuteScalarAsync() ?? false);
            if (!hasRestaurants)
            {
                await ExecuteSqlFileAsync(connection, testDataPath);
            }
        }
    }
    finally
    {
        await using var unlockCommand = new NpgsqlCommand(
            "SELECT pg_advisory_unlock(71991642);", connection);
        await unlockCommand.ExecuteNonQueryAsync();
    }
}

static async Task ExecuteSqlFileAsync(NpgsqlConnection connection, string path)
{
    if (!File.Exists(path))
    {
        throw new FileNotFoundException("Required database SQL script is missing.", path);
    }

    var sql = await File.ReadAllTextAsync(path);
    await using var command = new NpgsqlCommand(sql, connection);
    await command.ExecuteNonQueryAsync();
}
