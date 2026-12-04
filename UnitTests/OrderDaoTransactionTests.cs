using System;
using System.Collections.Generic;
using System.Text;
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
    public class OrderDaoTransactionTests
    {
        private string _connectionString = null!;

        private int _restaurantId;
        private int _foodItemId;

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

            // Retrieve existing test data from TestData.txt
            var testData = connection.QuerySingleOrDefault<(int RestaurantId, int FoodItemId)>(
                """
                SELECT
                    r."restaurantId" AS "RestaurantId",
                    f."foodItemId" AS "FoodItemId"
                FROM mealmate_v1."Restaurant" r
                JOIN mealmate_v1."Menu" m
                    ON m."restaurantId_fk" = r."restaurantId"
                JOIN mealmate_v1."FoodCategory" fc
                    ON fc."menuId_fk" = m."menuId"
                JOIN mealmate_v1."FoodItem" f
                    ON f."categoryId_fk" = fc."categoryId"
                WHERE r."name" = 'Burger House'
                  AND f."name" = 'Cheeseburger'
                LIMIT 1;
                """);

            _restaurantId = testData.RestaurantId;
            _foodItemId = testData.FoodItemId;
        }

        // TEST 1:
        //Sikre at Order, og OrderLines blvier rolledback når OrderLines fejler.

        [Test]
        public void CreateOrder_ShouldRollbackOrderAndOrderLines_WhenOrderLineFails()
        {
            // Arrange
            var createdAt = GetUniqueTimestamp();

            var order = CreateOrder(createdAt);

            // Add an invalid food item.
            // This should cause a foreign key violation.
            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = -1,
                Quantity = 1,
                UnitPrice = 50
            });

            var orderDao = CreateOrderDao();

            // Act
            Assert.Throws<PostgresException>(() =>
                orderDao.CreateOrder(order, null));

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

            Assert.That(orderCount, Is.EqualTo(0),
                "The order should have been rolled back.");

            Assert.That(orderLineCount, Is.EqualTo(0),
                "All order lines should have been rolled back.");
        }

        // TEST 2:
        //Sikre at Customer, Order, og OrderLines blvier rolledback når Order oprettelse fejler.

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

            // Add an invalid food item.
            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = -1,
                Quantity = 1,
                UnitPrice = 50
            });

            var orderDao = CreateOrderDao();

            // Act
            Assert.Throws<PostgresException>(() =>
                orderDao.CreateOrder(order, customer));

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

            Assert.That(customerCount, Is.EqualTo(0),
                "The customer should have been rolled back.");

            Assert.That(orderCount, Is.EqualTo(0),
                "The order should have been rolled back.");

            Assert.That(orderLineCount, Is.EqualTo(0),
                "The order lines should have been rolled back.");
        }

        // TEST 3:
        // Sikre at transactions bliver committed korrekt, og persister i databasen når alt er korrekt.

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

            // Add another valid order line.
            order.OrderLines.Add(new OrderLine
            {
                FoodItemId = _foodItemId,
                Quantity = 2,
                UnitPrice = 50
            });

            var orderDao = CreateOrderDao();

            int orderId = 0;

            // Act
            orderId = orderDao.CreateOrder(order, customer);

            // Assert
            using var connection =
                new NpgsqlConnection(_connectionString);

            connection.Open();

            try
            {
                // Verify customer was committed.
                var customerCount = connection.QuerySingle<int>(
                    """
            SELECT COUNT(*)
            FROM mealmate_v1."Customer"
            WHERE "email" = @Email;
            """,
                    new { customer.Email });

                // Verify order was committed.
                var orderCount = connection.QuerySingle<int>(
                    """
            SELECT COUNT(*)
            FROM mealmate_v1."Order"
            WHERE "orderId" = @OrderId
              AND "createdAt" = @CreatedAt;
            """,
                    new { OrderId = orderId, CreatedAt = createdAt });

                // Verify both order lines were committed.
                var orderLineCount = connection.QuerySingle<int>(
                    """
            SELECT COUNT(*)
            FROM mealmate_v1."OrderLine"
            WHERE "orderId_fk" = @OrderId;
            """,
                    new { OrderId = orderId });

                // Verify customer is connected to the order.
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

                Assert.That(orderId, Is.GreaterThan(0));
                Assert.That(customerCount, Is.EqualTo(1));
                Assert.That(orderCount, Is.EqualTo(1));
                Assert.That(orderLineCount, Is.EqualTo(2));
                Assert.That(customerId, Is.EqualTo(savedCustomerId));
            }
            finally
            {
                // Clean up test data after successful commit.
                using var cleanupTransaction = connection.BeginTransaction();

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

        //Opretter OrderDao og CustomerDao.
        private OrderDao CreateOrderDao()
        {
            var customerDao = new CustomerDao(_connectionString);

            return new OrderDao(
                _connectionString,
                customerDao);
        }

        //Opretter en ordre med en korrekt order.
        private Order CreateOrder(DateTime createdAt)
        {
            return new Order
            {
                RestaurantId = _restaurantId,
                OrderType = OrderType.Physical,
                OrderStatus = OrderStatus.Confirmed,
                CreatedAt = createdAt,
                Total = 79,

                OrderLines = new System.Collections.Generic.List<OrderLine>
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

        //PostgreSQL timestamp method.
        private static DateTime GetUniqueTimestamp()
        {
            var now = DateTime.UtcNow;

            return new DateTime(
                now.Ticks - now.Ticks % 10,
                DateTimeKind.Utc);
        }
    }
}
