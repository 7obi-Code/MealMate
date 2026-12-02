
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

        public RestaurantsController(
            IFRestaurantDao restaurantDao,
            IFKitchenStationDao kitchenStationDao)
        {
            _restaurantDao = restaurantDao;
            _kitchenStationDao = kitchenStationDao;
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
                return NotFound();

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
                isAcceptingOrders
            );

            if (!updated)
                return NotFound();

            return Ok();
        }
    }
}
