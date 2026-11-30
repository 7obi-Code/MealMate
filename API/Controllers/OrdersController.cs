using DataAccess.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class OrdersController : ControllerBase
    {
        private readonly IFOrderDao _orderDao;

        public OrdersController(IFOrderDao orderDao)
        {
            _orderDao = orderDao;
        }

        [HttpGet]
        public IActionResult Get()
        {
            return Ok();
        }

        [HttpGet("{restaurantId}/FoodItemSales")]
        public IActionResult GetFoodItemSales(int restaurantId)
        {
            if (restaurantId <= 0)
                return BadRequest();

            var sales = _orderDao.GetFoodItemSalesByRestaurantId(restaurantId);

            return Ok(sales);
        }

        [HttpGet("{restaurantId}/Active")]
        public IActionResult GetActiveOrders(int restaurantId)
        {
            if (restaurantId <= 0)
                return BadRequest();

            var orders = _orderDao.GetActiveOrdersByRestaurantId(restaurantId);

            return Ok(orders);
        }
    }
}