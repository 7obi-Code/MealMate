
using Dapper;
using DataAccess.DTOs;
using DataAccess.Interfaces;
using DataAccess.Model;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace DataAccess.DAO
{
    public class OrderDao(
        string connectionString,
        IFCustomerDao customerDao,
        IFKitchenStationDao kitchenStationDao)
        : BaseDao(connectionString), IFOrderDao
    {
        private readonly IFCustomerDao _customerDao = customerDao;

        private readonly IFKitchenStationDao _kitchenStationDao = kitchenStationDao;

        public int CreateOrder(
            Order order,
            Customer? customer,
            Dictionary<int, int> capacityReservations)
        {
            ArgumentNullException.ThrowIfNull(capacityReservations);

            if (capacityReservations.Count == 0 ||
                capacityReservations.Any(reservation => reservation.Value <= 0))
            {
                throw new ArgumentException(
                    "Ordren mangler gyldige kapacitetsreservationer.");
            }

            // Opret og åbn databaseforbindelse
            using var connection = CreateConnection();
            connection.Open();

            // Start databasetransaktion
            using var transaction = connection.BeginTransaction(
                IsolationLevel.ReadCommitted);

            try
            {
                // 1. Reserver køkkenkapacitet med conditional updates
                foreach (var reservation in capacityReservations
                    .OrderBy(reservation => reservation.Key))
                {
                    bool capacityReserved =
                        _kitchenStationDao.ReserveCapacity(
                            reservation.Key,
                            reservation.Value,
                            connection,
                            transaction);

                    // Afbryd transaktionen, hvis kapaciteten
                    // er blevet optaget af en anden ordre
                    if (!capacityReserved)
                    {
                        throw new InvalidOperationException(
                            "Der er ikke længere tilstrækkelig køkkenkapacitet. Vælg et nyt afhentningstidspunkt.");
                    }
                }

                // 2. Opret kunden, hvis kundeoplysninger er angivet
                if (customer != null)
                {
                    order.CustomerId = _customerDao.CreateCustomer(
                        customer,
                        connection,
                        transaction);
                }

                // 3. Opret ordren
                string sqlOrder = """
            INSERT INTO mealmate_v1."Order"
                ("customerId_fk", "restaurantId_fk",
                 "orderType", "orderStatus", "createdAt",
                 "requestedPickupTime", "estimatedReadyTime", "total")
            VALUES
                (@CustomerId, @RestaurantId,
                 @OrderType, @OrderStatus, @CreatedAt,
                 @RequestedPickupTime, @EstimatedReadyTime, @Total)
            RETURNING "orderId";
            """;

                int orderId = connection.QuerySingle<int>(
                    sqlOrder,
                    new
                    {
                        order.CustomerId,
                        order.RestaurantId,
                        OrderType = order.OrderType.ToString(),
                        OrderStatus = order.OrderStatus.ToString(),
                        order.CreatedAt,
                        order.RequestedPickupTime,
                        order.EstimatedReadyTime,
                        order.Total
                    },
                    transaction);

                // 4. Opret ordrelinjerne
                string sqlOrderLine = """
            INSERT INTO mealmate_v1."OrderLine"
                ("orderId_fk", "foodItemId_fk",
                 "quantity", "unitPrice")
            VALUES
                (@OrderId, @FoodItemId,
                 @Quantity, @UnitPrice);
            """;

                foreach (var orderLine in order.OrderLines)
                {
                    connection.Execute(
                        sqlOrderLine,
                        new
                        {
                            OrderId = orderId,
                            orderLine.FoodItemId,
                            orderLine.Quantity,
                            orderLine.UnitPrice
                        },
                        transaction);
                }

                // 5. Gennemfør hele transaktionen
                transaction.Commit();

                return orderId;
            }
            catch
            {
                // Rul ordre, kunde, ordrelinjer og
                // alle kapacitetsreservationer tilbage ved fejl
                transaction.Rollback();

                throw;
            }
        }

        public List<FoodItemSalesDto> GetFoodItemSalesByRestaurantId(
            int restaurantId)
        {
            const string sql = @"
                SELECT
                    f.""foodItemId"" AS ""FoodItemId"",
                    f.""name"" AS ""FoodItemName"",
                    SUM(ol.""quantity"")::INTEGER AS ""QuantitySold""
                FROM mealmate_v1.""Order"" o
                JOIN mealmate_v1.""OrderLine"" ol
                    ON ol.""orderId_fk"" = o.""orderId""
                JOIN mealmate_v1.""FoodItem"" f
                    ON f.""foodItemId"" = ol.""foodItemId_fk""
                WHERE
                    o.""restaurantId_fk"" = @RestaurantId
                    AND o.""createdAt"" >= @StartOfDay
                    AND o.""createdAt"" < @EndOfDay
                    AND o.""orderStatus"" NOT IN ('Cart', 'Cancelled')
                GROUP BY
                    f.""foodItemId"",
                    f.""name""
                ORDER BY
                    ""QuantitySold"" DESC;";

            using var connection = CreateConnection();

            return connection.Query<FoodItemSalesDto>(sql, new
            {
                RestaurantId = restaurantId,
                StartOfDay = DateTime.Today,
                EndOfDay = DateTime.Today.AddDays(1)
            }).ToList();
        }

        public List<ActiveOrderDto> GetActiveOrdersByRestaurantId(
            int restaurantId)
        {
            const string sql = @"
                SELECT
                    o.""orderId"" AS ""OrderId"",
                    o.""orderStatus"" AS ""OrderStatus"",
                    o.""requestedPickupTime"" AS ""RequestedPickupTime"",
                    o.""estimatedReadyTime"" AS ""EstimatedReadyTime"",
                    ol.""quantity"" AS ""Quantity"",
                    f.""name"" AS ""FoodItemName""
                FROM mealmate_v1.""Order"" o
                LEFT JOIN mealmate_v1.""OrderLine"" ol
                    ON ol.""orderId_fk"" = o.""orderId""
                LEFT JOIN mealmate_v1.""FoodItem"" f
                    ON f.""foodItemId"" = ol.""foodItemId_fk""
                WHERE
                    o.""restaurantId_fk"" = @RestaurantId
                    AND LOWER(o.""orderStatus"") NOT IN
                        ('cart', 'completed', 'cancelled')
                ORDER BY o.""createdAt"" ASC;";

            using var connection = CreateConnection();

            var orderDictionary = new Dictionary<int, ActiveOrderDto>();

            connection.Query<ActiveOrderDto, ActiveOrderLineDto, ActiveOrderDto>(
                sql,
                (order, line) =>
                {
                    if (!orderDictionary.TryGetValue(
                        order.OrderId, out var existingOrder))
                    {
                        existingOrder = order;
                        orderDictionary.Add(existingOrder.OrderId, existingOrder);
                    }

                    if (line != null && !string.IsNullOrEmpty(line.FoodItemName))
                        existingOrder.OrderLines.Add(line);

                    return existingOrder;
                },
                new { RestaurantId = restaurantId },
                splitOn: "Quantity"
            );

            return orderDictionary.Values.ToList();
        }
    }
}
