using System;
using System.Collections.Generic;
using System.Data;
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
        private FakeKitchenStationDao _kitchenStationDao = null!;
        private PickupTimeService _pickupTimeService = null!;
        private OrderService _service = null!;

        [SetUp]
        public void Setup()
        {
            _orderDao = new FakeOrderDao();
            _customerDao = new FakeCustomerDao();
            _restaurantDao = new FakeRestaurantDao();
            _kitchenStationDao = new FakeKitchenStationDao();
            _pickupTimeService = new PickupTimeService();

            _kitchenStationDao.Stations = CreateKitchenStations();

            _service = new OrderService(
                _orderDao,
                _customerDao,
                _restaurantDao,
                _kitchenStationDao,
                _pickupTimeService);
        }

        // Test 1: Mængden af madvarer må ikke være 0.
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

        // Test 2: Onlineordrer skal afvises, når restauranten
        // har lukket for onlinebestillinger.
        [Test]
        public void CreateOrder_ShouldRejectOnlineOrderWhenOnlineSalesAreClosed()
        {
            // Arrange
            _restaurantDao.Restaurant = CreateRestaurant(false);

            var order = CreateValidOrder();
            order.OrderType = OrderType.Online;

            var customer = new Customer
            {
                FirstName = "Test",
                LastName = "Customer",
                Email = "test@test.dk",
                PhoneNumber = "+4523456789"
            };

            // Act & Assert
            var exception = Assert.Throws<ArgumentException>(() =>
                _service.CreateOrder(order, customer));

            Assert.That(exception!.Message,
                Does.Contain("modtager ikke onlinebestillinger"));

            Assert.That(_orderDao.CreateOrderCalled, Is.False);
        }

        // Fysiske ordrer skal fortsat kunne gennemføres,
        // selvom restauranten har lukket for onlinebestillinger.
        [Test]
        public void CreateOrder_ShouldAcceptPhysicalOrderWhenOnlineSalesAreClosed()
        {
            // Arrange
            _restaurantDao.Restaurant = CreateRestaurant(false);

            var order = CreateValidOrder();

            // Act
            var result = _service.CreateOrder(order, null);

            // Assert
            Assert.That(result, Is.EqualTo(123));

            Assert.That(_orderDao.CreateOrderCalled, Is.True);

            Assert.That(order.OrderStatus,
                Is.EqualTo(OrderStatus.Confirmed));
        }

        // Test 4: En ordre må ikke indeholde ugyldige madvarer.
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

        // Test 5: Ordrens total skal beregnes korrekt
        // ud fra madvarernes aktuelle priser.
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

        // Test 6: Ordren skal sende den korrekte
        // kapacitetsfordeling videre til OrderDao.
        [Test]
        public void CreateOrder_ShouldCalculateCorrectCapacityReservations()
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
            _service.CreateOrder(order, null);

            // Assert
            Assert.That(_orderDao.CreateOrderCalled, Is.True);

            Assert.That(
                _orderDao.CapacityReservations.Count,
                Is.EqualTo(1));

            Assert.That(
                _orderDao.CapacityReservations[1],
                Is.EqualTo(5));

            Assert.That(
                order.EstimatedReadyTime,
                Is.EqualTo(
                    _kitchenStationDao.Stations[0]
                        .CapacitySlots[0]
                        .StartTime.AddMinutes(10)));
        }

        // Test 7: Ordren skal afvises, hvis der ikke
        // er tilstrækkelig køkkenkapacitet.
        [Test]
        public void CreateOrder_ShouldRejectInsufficientKitchenCapacity()
        {
            // Arrange
            _restaurantDao.Restaurant = CreateRestaurant(true);

            var order = CreateValidOrder();

            // Køkkenstationen har en kapacitet på 10.
            // Alle timeslots er allerede fuldt reserveret.
            foreach (var station in _kitchenStationDao.Stations)
            {
                foreach (var slot in station.CapacitySlots)
                {
                    slot.ReservedQuantity =
                        station.CapacityPerInterval;
                }
            }

            // Act & Assert
            Assert.Throws<InvalidOperationException>(() =>
                _service.CreateOrder(order, null));

            Assert.That(_orderDao.CreateOrderCalled, Is.False);
        }

        // Opretter en gyldig fysisk ordre til tests.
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

        // Opretter køkkenstation og timeslots til tests.
        private static List<KitchenStation> CreateKitchenStations()
        {
            DateTime startTime = DateTime.UtcNow.AddMinutes(10);

            return new List<KitchenStation>
            {
                new KitchenStation
                {
                    KitchenStationId = 1,
                    RestaurantId = 1,
                    Name = "Test Kitchen Station",
                    CapacityPerInterval = 10,
                    IntervalMinutes = 10,

                    CapacitySlots = new List<StationCapacitySlot>
                    {
                        new StationCapacitySlot
                        {
                            SlotId = 1,
                            StartTime = startTime,
                            ReservedQuantity = 0
                        },

                        new StationCapacitySlot
                        {
                            SlotId = 2,
                            StartTime = startTime.AddMinutes(10),
                            ReservedQuantity = 0
                        },

                        new StationCapacitySlot
                        {
                            SlotId = 3,
                            StartTime = startTime.AddMinutes(20),
                            ReservedQuantity = 0
                        }
                    }
                }
            };
        }

        // Opretter en restaurant med to madvarer til tests.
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
                                        KitchenStationId = 1,
                                        PreparationMinutes = 10,

                                        Prices = new List<Price>
                                        {
                                            new Price
                                            {
                                                Amount = 100,
                                                ValidFrom =
                                                    DateTime.UtcNow.AddDays(-1)
                                            }
                                        }
                                    },

                                    new FoodItem
                                    {
                                        FoodItemId = 2,
                                        Name = "Fries",
                                        IsAvailable = true,
                                        KitchenStationId = 1,
                                        PreparationMinutes = 10,

                                        Prices = new List<Price>
                                        {
                                            new Price
                                            {
                                                Amount = 50,
                                                ValidFrom =
                                                    DateTime.UtcNow.AddDays(-1)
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

        public Dictionary<int, int> CapacityReservations
        {
            get;
            private set;
        } = new();

        public int CreateOrder(
            Order order,
            Customer? customer,
            Dictionary<int, int> capacityReservations)
        {
            CreateOrderCalled = true;

            CapacityReservations =
                new Dictionary<int, int>(capacityReservations);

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
            IDbConnection connection,
            IDbTransaction transaction)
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

        public bool UpdateOnlineSales(
            int restaurantId,
            bool isAcceptingOrders)
        {
            return true;
        }
    }

    public class FakeKitchenStationDao : IFKitchenStationDao
    {
        public List<KitchenStation> Stations { get; set; } = new();

        public List<KitchenStation> GetKitchenStationsByRestaurantId(
            int restaurantId)
        {
            return Stations;
        }

        public bool ReserveCapacity(
            int slotId,
            int quantity,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            return true;
        }
    }
}