using Microsoft.AspNetCore.Mvc;
using BusinessLogic.Interfaces;
using Contracts.Requests;
using Contracts.Responses;
using DataAccess.Model;
using DataAccess.Enums;

namespace API.Controllers
{
    [ApiController]
    [Route("api/v1/[controller]")]
    public class OrdersController(IFOrderService orderService)
        : ControllerBase
    {
        private readonly IFOrderService _orderService = orderService;

        [HttpPost]
        public IActionResult CreateOrder(
            [FromBody] CreateOrderRequest request)
        {
            try
            {
                // Map customer DTO to Customer.
                var customer = new Customer
                {
                    FirstName = request.Customer.FirstName,
                    LastName = request.Customer.LastName,
                    Email = request.Customer.Email,
                    PhoneNumber = request.Customer.PhoneNumber,

                    PostalCode = string.IsNullOrWhiteSpace(
                        request.Customer.PostalCode)
                        ? null
                        : new PostalCode
                        {
                            Code = request.Customer.PostalCode
                        }
                };

                // Map order DTO to Order.
                var order = new Order
                {
                    RestaurantId = request.RestaurantId,
                    OrderType = OrderType.Online,
                    RequestedPickupTime = request.RequestedPickupTime,

                    OrderLines = request.OrderLines.Select(line =>
                        new OrderLine
                        {
                            FoodItemId = line.FoodItemId,
                            Quantity = line.Quantity,
                            UnitPrice = line.UnitPrice
                        }).ToList()
                };

                // Validate and create the order.
                int orderId = _orderService.CreateOrder(order, customer);

                // Return the generated order ID.
                return StatusCode(
                    StatusCodes.Status201Created,
                    new CreateOrderResponse
                    {
                        OrderId = orderId
                    });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception)
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "Der opstod en fejl ved oprettelse af ordren."
                    });
            }
        }
    }
}