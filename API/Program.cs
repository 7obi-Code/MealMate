
using DataAccess.DAO;
using DataAccess.Interfaces;
using BusinessLogic.Interfaces;
using BusinessLogic.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Get the database connection string.
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' mangler.");

// Register KitchenStationDao.
builder.Services.AddScoped<IFKitchenStationDao>(provider =>
    new KitchenStationDao(connectionString));

// Register FoodItemIngredientDao.
builder.Services.AddScoped<IFFoodItemIngredientDao>(
    _ => new FoodItemIngredientDao(connectionString));

// Register FoodItemDao and inject FoodItemIngredientDao.
builder.Services.AddScoped<IFFoodItemDao>(services =>
    new FoodItemDao(
        connectionString,
        services.GetRequiredService<IFFoodItemIngredientDao>()));

// Register MenuDao and inject FoodItemDao.
builder.Services.AddScoped<IFMenuDao>(services =>
    new MenuDao(
        connectionString,
        services.GetRequiredService<IFFoodItemDao>()));

// Register RestaurantDao and inject MenuDao.
builder.Services.AddScoped<IFRestaurantDao>(services =>
    new RestaurantDao(
        connectionString,
        services.GetRequiredService<IFMenuDao>()));

// Register CustomerDao.
builder.Services.AddScoped<IFCustomerDao>(
    _ => new CustomerDao(connectionString));

// Register OrderDao.
// Register OrderDao and inject CustomerDao and KitchenStationDao.
builder.Services.AddScoped<IFOrderDao>(provider =>
    new OrderDao(
        connectionString,
        provider.GetRequiredService<IFCustomerDao>(),
        provider.GetRequiredService<IFKitchenStationDao>()));

// Register OrderService.
builder.Services.AddScoped<IFOrderService>(provider =>
    new OrderService(
        provider.GetRequiredService<IFOrderDao>(),
        provider.GetRequiredService<IFCustomerDao>(),
        provider.GetRequiredService<IFRestaurantDao>(),
        provider.GetRequiredService<IFKitchenStationDao>(),
        provider.GetRequiredService<IFPickupTimeService>()));

// Register FoodCategoryDao.
builder.Services.AddScoped<IFFoodCategoryDao>(
    _ => new FoodCategoryDao(connectionString));

// Register PickupTimeService.
builder.Services.AddScoped<IFPickupTimeService, PickupTimeService>();

builder.Services.AddSwaggerGen();
var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

app.Run();