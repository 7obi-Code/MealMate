using BusinessLogic.Interfaces;
using BusinessLogic.Services;
using Contracts.Requests;
using Contracts.Responses;
using DataAccess.Enums;
using DataAccess.Interfaces;
using DataAccess.Model;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class RestaurantsController : ControllerBase
    {
        private readonly IFRestaurantDao _restaurantDao;
        private readonly IFKitchenStationDao _kitchenStationDao;
        private readonly IFPickupTimeService _pickupTimeService;

        public RestaurantsController(
            IFRestaurantDao restaurantDao,
            IFKitchenStationDao kitchenStationDao,
            IFPickupTimeService pickupTimeService)
        {
            _restaurantDao = restaurantDao;
            _kitchenStationDao = kitchenStationDao;
            _pickupTimeService = pickupTimeService;
        }

        [HttpGet]
        public ActionResult<List<Restaurant>> GetAllRestaurants()
        {
            var restaurants = _restaurantDao.GetAllRestaurants();

            return Ok(restaurants);
        }

        [HttpGet("{restaurantId}")]
        public ActionResult<Restaurant> GetMenuById(int restaurantId)
        {
            var restaurant =
                _restaurantDao.GetRestaurantMenuById(restaurantId);

            if (restaurant == null)
            {
                return NotFound();
            }

            return Ok(restaurant);
        }

        [HttpGet("{restaurantId}/KitchenStations")]
        public ActionResult<List<KitchenStation>> GetKitchenStations(
            int restaurantId)
        {
            var stations =
                _kitchenStationDao.GetKitchenStationsByRestaurantId(
                    restaurantId);

            return Ok(stations);
        }

        [HttpPut("{restaurantId}/OnlineSales")]
        public IActionResult UpdateOnlineSales(
            int restaurantId,
            [FromBody] bool isAcceptingOrders)
        {
            bool updated = _restaurantDao.UpdateOnlineSales(
                restaurantId,
                isAcceptingOrders);

            if (!updated)
            {
                return NotFound();
            }

            return Ok();
        }

        [HttpPost("PickupTimes")]
        public ActionResult<CalculatePickupTimesResponse> CalculatePickupTimes(
            [FromBody] CalculatePickupTimesRequest request)
        {
            // Kontroller, at kurven indeholder madvarer
            if (request.Items == null || !request.Items.Any())
            {
                return BadRequest("Kurven er tom.");
            }

            // Valider madvarernes ID og antal
            if (request.Items.Any(item =>
                item.FoodItemId <= 0 || item.Quantity <= 0))
            {
                return BadRequest("Ugyldige varer eller antal.");
            }

            // Hent restauranten med tilhørende menukort
            var restaurant =
                _restaurantDao.GetRestaurantMenuById(
                    request.RestaurantId);

            if (restaurant == null)
            {
                return NotFound("Restauranten blev ikke fundet.");
            }

            // Hent madvarer fra restaurantens aktive menukort
            var foodItems = restaurant.Menus
                .Where(menu => menu.IsActive)
                .SelectMany(menu => menu.Categories)
                .SelectMany(category => category.FoodItems)
                .ToList();

            // Opret en midlertidig ordre til kapacitetsberegningen
            var order = new Order
            {
                CreatedAt = DateTime.UtcNow,
                OrderStatus = OrderStatus.Cart,
                OrderType = OrderType.Online
            };

            // Tilføj de validerede madvarer til ordren
            foreach (var item in request.Items)
            {
                var foodItem = foodItems.FirstOrDefault(
                    food => food.FoodItemId == item.FoodItemId
                            && food.IsAvailable);

                if (foodItem == null)
                {
                    return BadRequest(
                        $"FoodItem {item.FoodItemId} blev ikke fundet eller er ikke tilgængelig.");
                }

                order.OrderLines.Add(new OrderLine
                {
                    Order = order,
                    FoodItemId = foodItem.FoodItemId,
                    FoodItem = foodItem,
                    Quantity = item.Quantity
                });
            }

            // Hent restaurantens køkkenstationer og timeslots
            var stations =
                _kitchenStationDao.GetKitchenStationsByRestaurantId(
                    request.RestaurantId);

            if (stations == null || !stations.Any())
            {
                return BadRequest(
                    "Restauranten har ingen køkkenstationer.");
            }

            try
            {
                // Beregn mulige afhentningstidspunkter
                // på tværs af de relevante køkkenstationer
                var pickupTimes =
                    _pickupTimeService.CalculateAvailablePickupTimes(
                        order,
                        stations);

                // Beregn ordrens tidligste estimerede færdiggørelse
                var estimatedReadyTime =
                    _pickupTimeService.CalculateEstimatedReadyTime(
                        order,
                        stations);

                // Opret response med ventetid og afhentningstidspunkter
                var response = new CalculatePickupTimesResponse
                {
                    EstimatedWaitMinutes = Math.Max(
                        0,
                        (int)Math.Ceiling(
                            (estimatedReadyTime - DateTime.UtcNow)
                            .TotalMinutes)),

                    AvailablePickupTimes = pickupTimes
                };

                return Ok(response);
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(exception.Message);
            }
        }
    }
}