using System;
using System.Collections.Generic;
using System.Text;

using BusinessLogic.Services;
using DataAccess.Interfaces;
using DataAccess.Model;
using DataAccess.Enums;
using DataAccess.DTOs;

namespace UnitTests
{
    [TestFixture]
    public class OrderServiceTests
    {
        private FakeOrderDao _orderDao = null!;
        private FakeCustomerDao _customerDao = null!;
        private FakeRestaurantDao _restaurantDao = null!;
        private OrderService _service = null!;

        [SetUp]
        public void Setup()
        {
            _orderDao = new FakeOrderDao();
            _customerDao = new FakeCustomerDao();
            _restaurantDao = new FakeRestaurantDao();

            _service = new OrderService(
                _orderDao,
                _customerDao,
                _restaurantDao);
        }

        // Test 1: Mængden af madvarer KAN ikke være 0.
        [Test]
        public void CreateOrder_ShouldRejectInvalidQuantity()
        {
            // Arrange
            var order = new Order
            {
                RestaurantId = 1,
                OrderType = OrderType.Physical,
                OrderLines = new List<OrderLine>
                {
                    new OrderLine
                    {
                        FoodItemId = 1,
                        Quantity = 0,
                        UnitPrice = 100
                    }
                }
            };

            // Act & Assert
            Assert.Throws<ArgumentException>(() =>
                _service.CreateOrder(order, null));

            Assert.That(_orderDao.CreateOrderCalled, Is.False);
        }

        // Test 2: En order må ikke kunne gå i gennem hvis restauranten har lukket for online bestillinger.
        [Test]
        public void CreateOrder_ShouldRejectWhenRestaurantIsClosed()
        {
            // Arrange
            _restaurantDao.Restaurant = CreateRestaurant(false);

            var order = CreateValidOrder();

            // Act & Assert
            var exception = Assert.Throws<ArgumentException>(() =>
                _service.CreateOrder(order, null));

            Assert.That(exception!.Message,
                Does.Contain("modtager ikke bestillinger"));

            Assert.That(_orderDao.CreateOrderCalled, Is.False);
        }

        // Test 3: En order må ikke kunne indholde ugyldige madvarer via FoodItemId.
        [Test]
        public void CreateOrder_ShouldRejectUnavailableFoodItem()
        {
            // Arrange
            _restaurantDao.Restaurant = CreateRestaurant(true);

            var order = CreateValidOrder();
            order.OrderLines[0].FoodItemId = 999;

            // Act & Assert
            var exception = Assert.Throws<ArgumentException>(() =>
                _service.CreateOrder(order, null));

            Assert.That(exception!.Message,
                Does.Contain("ikke længere tilgængelig"));

            Assert.That(_orderDao.CreateOrderCalled, Is.False);
        }

        // Test 4: Order totalen skal udregnes korrekt udfra menuens nuværende pris.
        [Test]
        public void CreateOrder_ShouldCalculateCorrectOrderTotal()
        {
            // Arrange
            _restaurantDao.Restaurant = CreateRestaurant(true);

            var order = CreateValidOrder();

            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = 2,
                Quantity = 3,
                UnitPrice = 50
            });

            // Act
            var result = _service.CreateOrder(order, null);

            // Assert
            Assert.That(result, Is.EqualTo(123));

            Assert.That(order.OrderLines[0].SubTotal,
                Is.EqualTo(200));

            Assert.That(order.OrderLines[1].SubTotal,
                Is.EqualTo(150));

            Assert.That(order.Total, Is.EqualTo(350));

            Assert.That(order.OrderStatus,
                Is.EqualTo(OrderStatus.Confirmed));

            Assert.That(_orderDao.CreateOrderCalled, Is.True);
        }

        //Opretter en valid fysisk order til tests.
        private static Order CreateValidOrder()
        {
            return new Order
            {
                RestaurantId = 1,
                OrderType = OrderType.Physical,
                OrderLines = new List<OrderLine>
                {
                    new OrderLine
                    {
                        FoodItemId = 1,
                        Quantity = 2,
                        UnitPrice = 100
                    }
                }
            };
        }

        //Opretter en restaurant med 2 madvarer til tests.
        private static Restaurant CreateRestaurant(bool acceptingOrders)
        {
            return new Restaurant
            {
                RestaurantId = 1,
                Name = "Test Restaurant",
                IsAcceptingOrders = acceptingOrders,

                Menus = new List<Menu>
                {
                    new Menu
                    {
                        MenuId = 1,
                        IsActive = true,

                        Categories = new List<FoodCategory>
                        {
                            new FoodCategory
                            {
                                CategoryId = 1,

                                FoodItems = new List<FoodItem>
                                {
                                    new FoodItem
                                    {
                                        FoodItemId = 1,
                                        Name = "Burger",
                                        IsAvailable = true,
                                        Prices = new List<Price>
                                        {
                                            new Price
                                            {
                                                Amount = 100,
                                                ValidFrom = DateTime.UtcNow.AddDays(-1)
                                            }
                                        }
                                    },

                                    new FoodItem
                                    {
                                        FoodItemId = 2,
                                        Name = "Fries",
                                        IsAvailable = true,
                                        Prices = new List<Price>
                                        {
                                            new Price
                                            {
                                                Amount = 50,
                                                ValidFrom = DateTime.UtcNow.AddDays(-1)
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            };
        }
    }

    // Fake DAO implementations.
    public class FakeOrderDao : IFOrderDao
    {
        public bool CreateOrderCalled { get; private set; }

        public int CreateOrder(Order order, Customer? customer)
        {
            CreateOrderCalled = true;
            return 123;
        }

        public List<FoodItemSalesDto> GetFoodItemSalesByRestaurantId(
            int restaurantId)
        {
            return new List<FoodItemSalesDto>();
        }

        public List<ActiveOrderDto> GetActiveOrdersByRestaurantId(
            int restaurantId)
        {
            return new List<ActiveOrderDto>();
        }
    }

    public class FakeCustomerDao : IFCustomerDao
    {
        public int CreateCustomer(
            Customer customer,
            System.Data.IDbConnection connection,
            System.Data.IDbTransaction transaction)
        {
            return 1;
        }

        public Customer? GetCustomerById(int customerId)
        {
            return null;
        }

        public PostalCode? GetPostalCodeByCode(string postalCode)
        {
            return null;
        }
    }

    public class FakeRestaurantDao : IFRestaurantDao
    {
        public Restaurant? Restaurant { get; set; }

        public Restaurant? GetRestaurantMenuById(int restaurantId)
        {
            return Restaurant;
        }

        public List<Restaurant> GetAllRestaurants()
        {
            return new List<Restaurant>();
        }

        public bool UpdateOnlineSales(int restaurantId, bool isAcceptingOrders)
        {
            return true;
        }
    }
}

