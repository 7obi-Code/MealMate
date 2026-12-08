using System;
using System.Collections.Generic;
using System.Linq;
using Dapper;
using Npgsql;
using NUnit.Framework;
using Microsoft.Extensions.Configuration;
using DataAccess.DAO;
using DataAccess.Model;
using DataAccess.Enums;

namespace UnitTests
{
    [TestFixture]
    [NonParallelizable]
    public class OrderDaoTransactionTests
    {
        private string _connectionString = null!;

        private int _restaurantId;
        private int _foodItemId;
        private int _kitchenStationId;
        private int _slotId;

        [SetUp]
        public void Setup()
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.Development.json")
                .Build();

            _connectionString =
                configuration.GetConnectionString("DefaultConnection")!;

            if (string.IsNullOrWhiteSpace(_connectionString))
            {
                Assert.Ignore(
                    "DefaultConnection is missing from appsettings.Development.json.");
            }

            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Open();

            // Hent eksisterende testdata
            var testData = connection.QuerySingleOrDefault<
                (int RestaurantId, int FoodItemId, int KitchenStationId)>(
                """
                SELECT
                    r."restaurantId" AS "RestaurantId",
                    f."foodItemId" AS "FoodItemId",
                    f."KitchenStationId" AS "KitchenStationId"
                FROM mealmate_v1."Restaurant" r
                JOIN mealmate_v1."Menu" m
                    ON m."restaurantId_fk" = r."restaurantId"
                JOIN mealmate_v1."FoodCategory" fc
                    ON fc."menuId_fk" = m."menuId"
                JOIN mealmate_v1."FoodItem" f
                    ON f."categoryId_fk" = fc."categoryId"
                WHERE r."name" = 'Burger House'
                  AND f."name" = 'Cheeseburger'
                  AND f."KitchenStationId" IS NOT NULL
                LIMIT 1;
                """);

            _restaurantId = testData.RestaurantId;
            _foodItemId = testData.FoodItemId;
            _kitchenStationId = testData.KitchenStationId;

            if (_restaurantId <= 0 ||
                _foodItemId <= 0 ||
                _kitchenStationId <= 0)
            {
                Assert.Fail("De nødvendige testdata findes ikke.");
            }

            // Kontroller, at køkkenstationen har kapacitet
            // til de eksisterende transaktionstests
            int capacity = connection.QuerySingle<int>(
                """
                SELECT "CapacityPerInterval"
                FROM mealmate_v1."KitchenStation"
                WHERE "KitchenStationId" = @KitchenStationId;
                """,
                new { KitchenStationId = _kitchenStationId });

            if (capacity < 3)
            {
                Assert.Fail(
                    "Testene kræver mindst tre kapacitetsenheder.");
            }

            // Opret et separat timeslot til testen
            _slotId = connection.QuerySingle<int>(
                """
                INSERT INTO mealmate_v1."StationCapacitySlot"
                    ("KitchenStationId", "StartTime", "ReservedQuantity")
                VALUES
                    (@KitchenStationId, @StartTime, 0)
                RETURNING "SlotId";
                """,
                new
                {
                    KitchenStationId = _kitchenStationId,
                    StartTime = GetUniqueTimestamp().AddYears(10)
                });
        }

        [TearDown]
        public void TearDown()
        {
            // Fjern kun det timeslot, testen selv har oprettet
            if (_slotId <= 0)
            {
                return;
            }

            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Execute(
                """
                DELETE FROM mealmate_v1."StationCapacitySlot"
                WHERE "SlotId" = @SlotId;
                """,
                new { SlotId = _slotId });

            _slotId = 0;
        }

        // TEST 1:
        // Kontroller, at ordre, ordrelinjer og køkkenkapacitet
        // rulles tilbage, hvis en ordrelinje fejler.

        [Test]
        public void CreateOrder_ShouldRollbackOrderAndOrderLines_WhenOrderLineFails()
        {
            // Arrange
            var createdAt = GetUniqueTimestamp();

            var order = CreateOrder(createdAt);

            // Tilføj en ugyldig madvare.
            // Dette skal medføre en foreign key violation.
            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = -1,
                Quantity = 1,
                UnitPrice = 50
            });

            var capacityReservations = new Dictionary<int, int>
            {
                { _slotId, 2 }
            };

            var orderDao = CreateOrderDao();

            // Act
            Assert.Throws<PostgresException>(() =>
                orderDao.CreateOrder(
                    order,
                    null,
                    capacityReservations));

            // Assert
            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Open();

            var orderCount = connection.QuerySingle<int>(
                """
                SELECT COUNT(*)
                FROM mealmate_v1."Order"
                WHERE "createdAt" = @CreatedAt;
                """,
                new { CreatedAt = createdAt });

            var orderLineCount = connection.QuerySingle<int>(
                """
                SELECT COUNT(*)
                FROM mealmate_v1."OrderLine" ol
                JOIN mealmate_v1."Order" o
                    ON o."orderId" = ol."orderId_fk"
                WHERE o."createdAt" = @CreatedAt;
                """,
                new { CreatedAt = createdAt });

            var reservedQuantity = GetReservedQuantity(connection);

            Assert.That(orderCount, Is.EqualTo(0),
                "The order should have been rolled back.");

            Assert.That(orderLineCount, Is.EqualTo(0),
                "All order lines should have been rolled back.");

            Assert.That(reservedQuantity, Is.EqualTo(0),
                "Kitchen capacity should have been rolled back.");
        }

        // TEST 2:
        // Kontroller, at kunde, ordre, ordrelinjer og
        // køkkenkapacitet rulles tilbage ved fejl.

        [Test]
        public void CreateOrder_ShouldRollbackCustomerAndOrder_WhenOrderLineFails()
        {
            // Arrange
            var createdAt = GetUniqueTimestamp();

            var customer = new Customer
            {
                FirstName = "TransactionTest",
                LastName = "Customer",
                Email = $"transaction-{Guid.NewGuid()}@test.dk",
                PhoneNumber = "12345678"
            };

            var order = CreateOrder(createdAt);

            // Tilføj en ugyldig madvare
            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = -1,
                Quantity = 1,
                UnitPrice = 50
            });

            var capacityReservations = new Dictionary<int, int>
            {
                { _slotId, 2 }
            };

            var orderDao = CreateOrderDao();

            // Act
            Assert.Throws<PostgresException>(() =>
                orderDao.CreateOrder(
                    order,
                    customer,
                    capacityReservations));

            // Assert
            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Open();

            var customerCount = connection.QuerySingle<int>(
                """
                SELECT COUNT(*)
                FROM mealmate_v1."Customer"
                WHERE "email" = @Email;
                """,
                new { customer.Email });

            var orderCount = connection.QuerySingle<int>(
                """
                SELECT COUNT(*)
                FROM mealmate_v1."Order"
                WHERE "createdAt" = @CreatedAt;
                """,
                new { CreatedAt = createdAt });

            var orderLineCount = connection.QuerySingle<int>(
                """
                SELECT COUNT(*)
                FROM mealmate_v1."OrderLine" ol
                JOIN mealmate_v1."Order" o
                    ON o."orderId" = ol."orderId_fk"
                WHERE o."createdAt" = @CreatedAt;
                """,
                new { CreatedAt = createdAt });

            var reservedQuantity = GetReservedQuantity(connection);

            Assert.That(customerCount, Is.EqualTo(0),
                "The customer should have been rolled back.");

            Assert.That(orderCount, Is.EqualTo(0),
                "The order should have been rolled back.");

            Assert.That(orderLineCount, Is.EqualTo(0),
                "The order lines should have been rolled back.");

            Assert.That(reservedQuantity, Is.EqualTo(0),
                "Kitchen capacity should have been rolled back.");
        }

        // TEST 3:
        // Kontroller, at kunde, ordre, ordrelinjer og
        // køkkenkapacitet gemmes, når transaktionen lykkes.

        [Test]
        public void CreateOrder_ShouldCommitCustomerOrderAndOrderLines_WhenEverythingSucceeds()
        {
            // Arrange
            var createdAt = GetUniqueTimestamp();

            var customer = new Customer
            {
                FirstName = "TransactionTest",
                LastName = "SuccessfulCustomer",
                Email = $"transaction-success-{Guid.NewGuid()}@test.dk",
                PhoneNumber = "12345678"
            };

            var order = CreateOrder(createdAt);

            // Tilføj endnu en gyldig ordrelinje
            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = _foodItemId,
                Quantity = 2,
                UnitPrice = 50
            });

            order.Total = 179;

            var capacityReservations = new Dictionary<int, int>
            {
                { _slotId, 3 }
            };

            var orderDao = CreateOrderDao();

            int orderId = 0;

            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Open();

            try
            {
                // Act
                orderId = orderDao.CreateOrder(
                    order,
                    customer,
                    capacityReservations);

                // Assert: Kontroller kunden
                var customerCount = connection.QuerySingle<int>(
                    """
                    SELECT COUNT(*)
                    FROM mealmate_v1."Customer"
                    WHERE "email" = @Email;
                    """,
                    new { customer.Email });

                // Kontroller ordren
                var orderCount = connection.QuerySingle<int>(
                    """
                    SELECT COUNT(*)
                    FROM mealmate_v1."Order"
                    WHERE "orderId" = @OrderId
                      AND "createdAt" = @CreatedAt;
                    """,
                    new
                    {
                        OrderId = orderId,
                        CreatedAt = createdAt
                    });

                // Kontroller ordrelinjerne
                var orderLineCount = connection.QuerySingle<int>(
                    """
                    SELECT COUNT(*)
                    FROM mealmate_v1."OrderLine"
                    WHERE "orderId_fk" = @OrderId;
                    """,
                    new { OrderId = orderId });

                // Kontroller forbindelsen mellem kunden og ordren
                var customerId = connection.QuerySingle<int>(
                    """
                    SELECT "customerId_fk"
                    FROM mealmate_v1."Order"
                    WHERE "orderId" = @OrderId;
                    """,
                    new { OrderId = orderId });

                var savedCustomerId = connection.QuerySingle<int>(
                    """
                    SELECT "customerId"
                    FROM mealmate_v1."Customer"
                    WHERE "email" = @Email;
                    """,
                    new { customer.Email });

                // Kontroller den reserverede køkkenkapacitet
                var reservedQuantity = GetReservedQuantity(connection);

                Assert.That(orderId, Is.GreaterThan(0));
                Assert.That(customerCount, Is.EqualTo(1));
                Assert.That(orderCount, Is.EqualTo(1));
                Assert.That(orderLineCount, Is.EqualTo(2));
                Assert.That(customerId, Is.EqualTo(savedCustomerId));
                Assert.That(reservedQuantity, Is.EqualTo(3));
            }
            finally
            {
                // Fjern testdata efter testen
                using var cleanupTransaction =
                    connection.BeginTransaction();

                connection.Execute(
                    """
                    DELETE FROM mealmate_v1."OrderLine"
                    WHERE "orderId_fk" = @OrderId;
                    """,
                    new { OrderId = orderId },
                    cleanupTransaction);

                connection.Execute(
                    """
                    DELETE FROM mealmate_v1."Order"
                    WHERE "orderId" = @OrderId;
                    """,
                    new { OrderId = orderId },
                    cleanupTransaction);

                connection.Execute(
                    """
                    DELETE FROM mealmate_v1."Customer"
                    WHERE "email" = @Email;
                    """,
                    new { customer.Email },
                    cleanupTransaction);

                cleanupTransaction.Commit();
            }
        }

        // TEST 4:
        // Kontroller, at en ordre afvises, hvis reservationen
        // vil overskride køkkenstationens maksimale kapacitet.

        [Test]
        public void CreateOrder_ShouldRejectOrder_WhenCapacityIsExceeded()
        {
            // Arrange
            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Open();

            int capacity = connection.QuerySingle<int>(
                """
                SELECT "CapacityPerInterval"
                FROM mealmate_v1."KitchenStation"
                WHERE "KitchenStationId" = @KitchenStationId;
                """,
                new { KitchenStationId = _kitchenStationId });

            // Reserver al kapacitet undtagen én enhed
            connection.Execute(
                """
                UPDATE mealmate_v1."StationCapacitySlot"
                SET "ReservedQuantity" = @ReservedQuantity
                WHERE "SlotId" = @SlotId;
                """,
                new
                {
                    ReservedQuantity = capacity - 1,
                    SlotId = _slotId
                });

            var createdAt = GetUniqueTimestamp();

            var order = CreateOrder(createdAt);

            order.OrderLines[0].Quantity = 2;
            order.Total = 158;

            // Ordren kræver to kapacitetsenheder,
            // men der er kun én tilbage
            var capacityReservations = new Dictionary<int, int>
            {
                { _slotId, 2 }
            };

            var orderDao = CreateOrderDao();

            // Act
            Assert.Throws<InvalidOperationException>(() =>
                orderDao.CreateOrder(
                    order,
                    null,
                    capacityReservations));

            // Assert
            var reservedQuantity = GetReservedQuantity(connection);

            var orderCount = connection.QuerySingle<int>(
                """
                SELECT COUNT(*)
                FROM mealmate_v1."Order"
                WHERE "createdAt" = @CreatedAt;
                """,
                new { CreatedAt = createdAt });

            Assert.That(reservedQuantity,
                Is.EqualTo(capacity - 1));

            Assert.That(orderCount, Is.EqualTo(0));
        }

        // Opret OrderDao med de nødvendige dependencies
        private OrderDao CreateOrderDao()
        {
            var customerDao =
                new CustomerDao(_connectionString);

            var kitchenStationDao =
                new KitchenStationDao(_connectionString);

            return new OrderDao(
                _connectionString,
                customerDao,
                kitchenStationDao);
        }

        // Hent den reserverede kapacitet for testens timeslot
        private int GetReservedQuantity(NpgsqlConnection connection)
        {
            return connection.QuerySingle<int>(
                """
                SELECT "ReservedQuantity"
                FROM mealmate_v1."StationCapacitySlot"
                WHERE "SlotId" = @SlotId;
                """,
                new { SlotId = _slotId });
        }

        // Opret en gyldig fysisk ordre
        private Order CreateOrder(DateTime createdAt)
        {
            return new Order
            {
                RestaurantId = _restaurantId,
                OrderType = OrderType.Physical,
                OrderStatus = OrderStatus.Confirmed,
                CreatedAt = createdAt,
                Total = 79,

                OrderLines = new List<OrderLine>
                {
                    new OrderLine
                    {
                        FoodItemId = _foodItemId,
                        Quantity = 1,
                        UnitPrice = 79
                    }
                }
            };
        }

        // Tilpas timestamp til PostgreSQLs præcision
        private static DateTime GetUniqueTimestamp()
        {
            var now = DateTime.UtcNow;

            return new DateTime(
                now.Ticks - now.Ticks % 10,
                DateTimeKind.Utc);
        }
    }
}