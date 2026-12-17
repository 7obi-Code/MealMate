using APIClient;
using DataAccess.Model;
using DataAccess.DTOs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Website.Controllers;

[Authorize]
[Route("Manager")]
public class ManagerController : Controller
{
    private readonly OrderApiClient _orderApiClient;
    private readonly RestaurantApiClient _restaurantApiClient;
    private readonly FoodItemApiClient _foodItemApiClient;
    private readonly FoodCategoryApiClient _foodCategoryApiClient;
    private readonly IConfiguration _configuration;

    public ManagerController (RestaurantApiClient restaurantApiClient, FoodItemApiClient foodItemApiClient, FoodCategoryApiClient foodCategoryApiClient, OrderApiClient orderApiClient, IConfiguration configuration)
    {
        _restaurantApiClient = restaurantApiClient;
        _foodItemApiClient = foodItemApiClient;
        _foodCategoryApiClient = foodCategoryApiClient;
        _orderApiClient = orderApiClient;
        _configuration = configuration;
    }

    [AllowAnonymous]
    [HttpGet("Login")]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction(nameof(SelectRestaurant));
        }

        return View();
    }

    [AllowAnonymous]
    [HttpPost("Login")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("manager-login")]
    public async Task<IActionResult> Login(string? password)
    {
        var configuredPassword = _configuration["ManagerPassword"];
        if (string.IsNullOrEmpty(configuredPassword))
        {
            ModelState.AddModelError(string.Empty,
                "Manager sign-in is not configured. Set ManagerPassword in the service environment.");
            return View();
        }

        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(configuredPassword));
        var submittedHash = SHA256.HashData(Encoding.UTF8.GetBytes(password ?? string.Empty));
        if (!CryptographicOperations.FixedTimeEquals(expectedHash, submittedHash))
        {
            ModelState.AddModelError(string.Empty, "The manager password was not correct.");
            return View();
        }

        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.Name, "MealMate Manager"),
                new Claim(ClaimTypes.Role, "Manager")
            },
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        return RedirectToAction(nameof(SelectRestaurant));
    }

    [HttpPost("Logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet("SelectRestaurant")]
    public IActionResult SelectRestaurant()
    {
        var restaurants = _restaurantApiClient.GetAllRestaurants();

        return View(restaurants);
    }

    [HttpPost("SelectRestaurant")]
    [ValidateAntiForgeryToken]
    public IActionResult SelectRestaurant(int restaurantId)
    {
        var restaurants = _restaurantApiClient.GetAllRestaurants();

        var restaurant = restaurants.FirstOrDefault(
            r => r.RestaurantId == restaurantId);

        if (restaurant == null)
        {
            return NotFound();
        }

        HttpContext.Session.SetInt32("RestaurantId", restaurantId);

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("")]
    [HttpGet("Index")]
    public IActionResult Index()
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
        {
            return RedirectToAction(nameof(SelectRestaurant));
        }

        var restaurants = _restaurantApiClient.GetAllRestaurants();

        var restaurant = restaurants.FirstOrDefault(
            r => r.RestaurantId == restaurantId.Value);

        if (restaurant == null)
        {
            HttpContext.Session.Remove("RestaurantId");
            return RedirectToAction(nameof(SelectRestaurant));
        }

        return View(restaurant);
    }

    [HttpGet("FoodItemSales")]
    public IActionResult FoodItemSales()
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var sales = _orderApiClient.GetFoodItemSales(restaurantId.Value);

        return View(sales);
    }

    [HttpPost("ToggleOnlineSales")]
    [ValidateAntiForgeryToken]
    public IActionResult ToggleOnlineSales()
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var restaurant = _restaurantApiClient.GetAllRestaurants()
            .FirstOrDefault(r => r.RestaurantId == restaurantId.Value);

        if (restaurant == null)
            return NotFound();

        bool updated = _restaurantApiClient.UpdateOnlineSales(
            restaurantId.Value,
            !restaurant.IsAcceptingOrders
        );

        TempData[updated ? "Success" : "Error"] =
            updated
                ? $"Online sales {(restaurant.IsAcceptingOrders ? "disabled" : "enabled")} successfully."
                : "Could not update online sales.";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("FoodItems")]
    public IActionResult FoodItems()
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
        {
            return RedirectToAction(nameof(SelectRestaurant));
        }

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(restaurantId.Value);

        if (restaurant == null)
        {
            return NotFound();
        }

        return View(restaurant);
    }

    //Manager Funktion
    [HttpPost("FoodItems/Create")]
    [ValidateAntiForgeryToken]
    public IActionResult CreateFoodItem(CreateFoodItemRequest request)
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
        {
            return RedirectToAction(nameof(SelectRestaurant));
        }

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(restaurantId.Value);

        if (restaurant == null)
        {
            return NotFound();
        }

        bool categoryExists = restaurant.Menus
            .SelectMany(m => m.Categories)
            .Any(c => c.CategoryId == request.CategoryId);

        if (!categoryExists)
        {
            return BadRequest("Invalid category.");
        }

        if (string.IsNullOrWhiteSpace(request.Name) || request.Amount < 0)
        {
            return BadRequest("Invalid food item information.");
        }

        var result = _foodItemApiClient.CreateFoodItem(request);

        if (result == null)
        {
            TempData["Error"] = "Could not create food item.";
        }
        else
        {
            TempData["Success"] = "Food item created successfully.";
        }

        return RedirectToAction(nameof(FoodItems));
    }

    //Manager Funktion
    [HttpPost("FoodItems/Edit/{foodItemId}")]
    [ValidateAntiForgeryToken]
    public IActionResult EditFoodItem(int foodItemId, UpdateFoodItemRequest request)
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
        {
            return RedirectToAction(nameof(SelectRestaurant));
        }

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(restaurantId.Value);

        if (restaurant == null)
        {
            return NotFound();
        }

        bool foodItemExists = restaurant.Menus
            .SelectMany(m => m.Categories)
            .SelectMany(c => c.FoodItems)
            .Any(f => f.FoodItemId == foodItemId);

        if (!foodItemExists)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(request.Name) || request.Amount < 0)
        {
            return BadRequest("Invalid food item information.");
        }

        bool updated = _foodItemApiClient.UpdateFoodItem(foodItemId, request);

        TempData[updated ? "Success" : "Error"] =
            updated ? "Food item updated successfully." : "Could not update food item.";

        return RedirectToAction(nameof(FoodItems));
    }

    //Manager Funktion
    [HttpPost("FoodItems/Delete/{foodItemId}")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteFoodItem(int foodItemId)
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
        {
            return RedirectToAction(nameof(SelectRestaurant));
        }

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(restaurantId.Value);

        if (restaurant == null)
        {
            return NotFound();
        }

        bool foodItemExists = restaurant.Menus
            .SelectMany(m => m.Categories)
            .SelectMany(c => c.FoodItems)
            .Any(f => f.FoodItemId == foodItemId);

        if (!foodItemExists)
        {
            return NotFound();
        }

        bool deleted = _foodItemApiClient.DeleteFoodItem(foodItemId);

        TempData[deleted ? "Success" : "Error"] =
            deleted ? "Food item deleted successfully." : "Could not delete food item.";

        return RedirectToAction(nameof(FoodItems));
    }

    //Manager Funktion
    [HttpGet("Categories")]
    public IActionResult Categories()
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(restaurantId.Value);

        if (restaurant == null)
            return NotFound();

        return View(restaurant);
    }

    //Manager Funktion
    [HttpPost("Categories/Create")]
    [ValidateAntiForgeryToken]
    public IActionResult CreateCategory(CreateFoodCategoryRequest request)
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(restaurantId.Value);

        if (restaurant == null)
            return NotFound();

        var menu = restaurant.Menus.FirstOrDefault(m => m.MenuId == request.MenuId);

        if (menu == null || string.IsNullOrWhiteSpace(request.Name))
            return BadRequest();

        var availableIds = menu.Categories
            .SelectMany(c => c.FoodItems)
            .Select(f => f.FoodItemId)
            .ToHashSet();

        if (request.FoodItemIds.Any(id => !availableIds.Contains(id)))
            return BadRequest("Invalid food item.");

        bool created = _foodCategoryApiClient.CreateCategory(request);

        TempData[created ? "Success" : "Error"] =
            created ? "Category created successfully." : "Could not create category.";

        return RedirectToAction(nameof(Categories));
    }

    //Manager Funktion
    [HttpGet("ActiveOrders")]
    public IActionResult ActiveOrders()
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var orders = _orderApiClient.GetActiveOrders(restaurantId.Value);

        return View(orders);
    }

    //Manager funktion
    [HttpPost("Categories/Edit/{categoryId}")]
    [ValidateAntiForgeryToken]
    public IActionResult EditCategory(int categoryId, CreateFoodCategoryRequest request)
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(
            restaurantId.Value);

        if (restaurant == null)
            return NotFound();

        var menu = restaurant.Menus.FirstOrDefault(
            m => m.MenuId == request.MenuId);

        if (menu == null)
            return BadRequest("Invalid menu.");

        bool categoryExists = menu.Categories.Any(
            c => c.CategoryId == categoryId);

        if (!categoryExists)
            return NotFound();

        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest("Category name is required.");

        var availableIds = menu.Categories
            .SelectMany(c => c.FoodItems)
            .Select(f => f.FoodItemId)
            .ToHashSet();

        if (request.FoodItemIds.Any(id => !availableIds.Contains(id)))
            return BadRequest("Invalid food item.");

        bool updated = _foodCategoryApiClient.UpdateCategory(
            categoryId,
            request
        );

        TempData[updated ? "Success" : "Error"] =
            updated
                ? "Category updated successfully."
                : "Could not update category.";

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost("Categories/Delete/{categoryId}")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteCategory(int categoryId)
    {
        var restaurantId = HttpContext.Session.GetInt32("RestaurantId");

        if (restaurantId == null)
            return RedirectToAction(nameof(SelectRestaurant));

        var restaurant = _restaurantApiClient.GetRestaurantMenuById(
            restaurantId.Value);

        if (restaurant == null)
            return NotFound();

        bool categoryExists = restaurant.Menus
            .SelectMany(m => m.Categories)
            .Any(c => c.CategoryId == categoryId);

        if (!categoryExists)
            return NotFound();

        bool deleted = _foodCategoryApiClient.DeleteCategory(categoryId);

        TempData[deleted ? "Success" : "Error"] =
            deleted
                ? "Category deleted successfully. Its food items are now unassigned."
                : "Could not delete category.";

        return RedirectToAction(nameof(Categories));
    }

}
