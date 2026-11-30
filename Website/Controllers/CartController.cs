
using APIClient;
using Microsoft.AspNetCore.Mvc;
using Website.Extensions;
using Website.Models;

namespace Website.Controllers;

public class CartController : Controller
{
    private const string CartSessionKey = "MealMateCart";
<<<<<<< Updated upstream
=======
    private const string PickupTimesSessionKey = "MealMatePickupTimes";
    private const string SelectedPickupTimeSessionKey = "MealMateSelectedPickupTime";
>>>>>>> Stashed changes

    private readonly RestaurantApiClient _restaurantApiClient;

    public CartController(RestaurantApiClient restaurantApiClient)
    {
        _restaurantApiClient = restaurantApiClient;
    }

    [HttpGet]
    public IActionResult Index()
    {
        var cart = HttpContext.Session
            .GetObject<List<CartItem>>(CartSessionKey) ?? new();

        return View(cart);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Add(
        int foodItemId,
        int restaurantId,
        int quantity = 1,
        List<int>? selectedIngredientIds = null,
        bool customizationSubmitted = false)
    {
        if (quantity < 1)
            quantity = 1;

        var restaurant =
            _restaurantApiClient.GetRestaurantMenuById(restaurantId);

        if (restaurant == null || !restaurant.IsAcceptingOrders)
            return NotFound();

        var foodItem = restaurant.Menus
            .Where(menu => menu.IsActive)
            .SelectMany(menu => menu.Categories)
            .SelectMany(category => category.FoodItems)
            .FirstOrDefault(item =>
                item.FoodItemId == foodItemId && item.IsAvailable);

        if (foodItem == null)
            return NotFound();

        // Find rettens aktuelle pris.
        var currentPrice = foodItem.Prices
            .OrderByDescending(price => price.ValidFrom)
            .FirstOrDefault();

        if (currentPrice == null)
            return BadRequest("Retten har ingen tilgængelig pris.");

        // Find ingredienserne, der hører til retten.
        var availableIngredients = foodItem.Ingredients
            .Where(i => i.Ingredient != null)
            .ToList();

        // Find kundens valgte ingredienser.
        var selectedIds = customizationSubmitted
            ? selectedIngredientIds ?? new List<int>()
            : availableIngredients
                .Where(i => i.IsDefault)
                .Select(i => i.IngredientId)
                .ToList();

        // Valider ingrediensvalgene.
        if (selectedIds.Except(
                availableIngredients.Select(i => i.IngredientId))
            .Any())
        {
            return BadRequest("Ugyldigt ingrediensvalg.");
        }

        // Opret listen over valgte ingredienser.
        var selectedIngredients = availableIngredients
            .Where(i => selectedIds.Contains(i.IngredientId))
            .Select(i => new CartItemIngredient
            {
                IngredientId = i.IngredientId,
                Name = i.Ingredient!.Name,
                ExtraPrice = i.ExtraPrice
            })
            .ToList();

        // Find standardingredienser, som kunden har fravalgt.
        var removedIngredients = availableIngredients
            .Where(i =>
                i.IsDefault &&
                !selectedIds.Contains(i.IngredientId))
            .Select(i => i.Ingredient!.Name)
            .ToList();

        var cart = HttpContext.Session
            .GetObject<List<CartItem>>(CartSessionKey) ?? new();

        // Tjek om kurven indeholder varer fra en anden restaurant.
        if (cart.Any(item => item.RestaurantId != restaurantId))
        {
            TempData["CartWarning"] =
                "Din kurv indeholder allerede varer fra en anden restaurant. " +
                "Fjern varerne fra kurven, før du vælger en anden restaurant.";

            return RedirectToAction(
                "Index",
                "Restaurant",
                new { id = restaurantId, cartOpen = true });
        }

        // Find kun en eksisterende linje, hvis ingrediensvalgene er ens.
        var existingItem = cart.FirstOrDefault(item =>
            item.FoodItemId == foodItemId &&
            item.RestaurantId == restaurantId &&
            item.SelectedIngredients
                .Select(i => i.IngredientId)
                .OrderBy(id => id)
                .SequenceEqual(
                    selectedIngredients
                        .Select(i => i.IngredientId)
                        .OrderBy(id => id)));

        if (existingItem != null)
        {
            existingItem.Quantity += quantity;
            existingItem.RemovedIngredients = removedIngredients;
        }
        else
        {
            cart.Add(new CartItem
            {
                FoodItemId = foodItem.FoodItemId,
                RestaurantId = restaurantId,
                Name = foodItem.Name,
                BasePrice = currentPrice.Amount,
                Quantity = quantity,
                SelectedIngredients = selectedIngredients,
                RemovedIngredients = removedIngredients,
                PreparationMinutes = foodItem.PreparationMinutes
            });
        }

        // Gem kurven i session.
        HttpContext.Session.SetObject(CartSessionKey, cart);

<<<<<<< Updated upstream
=======
        // Beregn nye afhentningstidspunkter.
        var pickupTimes = CalculateAvailablePickupTimes(
            cart,
            restaurantId);

        HttpContext.Session.SetObject(
            PickupTimesSessionKey,
            pickupTimes);

        // Kunden skal vælge igen, når kurven ændres.
        HttpContext.Session.Remove(SelectedPickupTimeSessionKey);

>>>>>>> Stashed changes
        return RedirectToAction(
            "Index",
            "Restaurant",
            new { id = restaurantId, cartOpen = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Remove(int foodItemId, int restaurantId)
    {
        var cart = HttpContext.Session
            .GetObject<List<CartItem>>(CartSessionKey) ?? new();

        cart.RemoveAll(item =>
            item.FoodItemId == foodItemId &&
            item.RestaurantId == restaurantId);

        HttpContext.Session.SetObject(CartSessionKey, cart);

<<<<<<< Updated upstream
        return RedirectToAction(
            "Index",
            "Restaurant",
=======
        // Opdater ventetiden efter fjernelse.
        var pickupTimes = CalculateAvailablePickupTimes(
            cart,
            restaurantId);

        HttpContext.Session.SetObject(
            PickupTimesSessionKey,
            pickupTimes);

        HttpContext.Session.Remove(SelectedPickupTimeSessionKey);

        return RedirectToAction(
            "Index",
            "Restaurant",
            new { id = restaurantId, cartOpen = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SelectPickupTime(
    long pickupTimeTicks,
    int restaurantId)
    {
        var availableTimes = HttpContext.Session
            .GetObject<List<DateTime>>(PickupTimesSessionKey) ?? new();

        // Sammenlign tidspunktet via ticks.
        var selectedTime = availableTimes.FirstOrDefault(
            time => time.Ticks == pickupTimeTicks);

        if (selectedTime == default)
        {
            TempData["CartWarning"] =
                "Det valgte afhentningstidspunkt er ikke længere tilgængeligt.";

            return RedirectToAction(
                "Index",
                "Restaurant",
                new { id = restaurantId, cartOpen = true });
        }

        HttpContext.Session.SetObject(
            SelectedPickupTimeSessionKey,
            selectedTime);

        return RedirectToAction(
            "Index",
            "Restaurant",
            new { id = restaurantId, cartOpen = true });
    }

    // Beregner ventetid med en midlertidig teststation.
    private List<DateTime> CalculateAvailablePickupTimes(
    List<CartItem> cart,
    int restaurantId)
    {
        if (!cart.Any())
            return new List<DateTime>();

        var restaurant =
            _restaurantApiClient.GetRestaurantMenuById(restaurantId);

        if (restaurant == null)
            return new List<DateTime>();

        var foodItems = restaurant.Menus
            .Where(menu => menu.IsActive)
            .SelectMany(menu => menu.Categories)
            .SelectMany(category => category.FoodItems)
            .ToList();

        var order = new Order
        {
            CreatedAt = DateTime.Now,
            OrderStatus = "Cart",
            OrderType = "Pickup"
        };

        foreach (var cartItem in cart)
        {
            var foodItem = foodItems.FirstOrDefault(
                item => item.FoodItemId == cartItem.FoodItemId);

            if (foodItem == null)
                continue;

            order.OrderLines.Add(new OrderLine
            {
                Order = order,
                FoodItemId = foodItem.FoodItemId,
                FoodItem = foodItem,
                Quantity = cartItem.Quantity,
                UnitPrice = cartItem.UnitPrice,
                SubTotal = cartItem.SubTotal
            });
        }

        if (!order.OrderLines.Any())
            return new List<DateTime>();

        // Midlertidig teststation.
        var station = new KitchenStation
        {
            Name = "Testkøkken",
            CapacityPerInterval = 3,
            IntervalMinutes = 10
        };

        // Opret 48 intervaller svarende til 8 timer.
        station.CapacitySlots = Enumerable.Range(0, 48)
            .Select(i => new StationCapacitySlot
            {
                SlotId = i + 1,
                StartTime = order.CreatedAt.AddMinutes(
                    i * station.IntervalMinutes),
                ReservedQuantity = 0
            })
            .ToList();

        return _pickupTimeService.CalculateAvailablePickupTimes(
            order,
            station,
            windowHours: 8,
            intervalMinutes: 10);
>>>>>>> Stashed changes
    }
}
