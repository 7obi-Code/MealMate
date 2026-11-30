using Dapper;
using DataAccess.DTOs;
using DataAccess.Interfaces;
using DataAccess.Model;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
namespace DataAccess.DAO;

public class OrderDao : IFOrderDao
{
    private readonly string _connectionString;

    public OrderDao(string connectionString)
    {
        _connectionString = connectionString;
    }

    public List<FoodItemSalesDto> GetFoodItemSalesByRestaurantId(int restaurantId)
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

        using var connection = new NpgsqlConnection(_connectionString);

        return connection.Query<FoodItemSalesDto>(sql, new
        {
            RestaurantId = restaurantId,
            StartOfDay = DateTime.Today,
            EndOfDay = DateTime.Today.AddDays(1)
        }).ToList();
    }

    public List<ActiveOrderDto> GetActiveOrdersByRestaurantId(int restaurantId)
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
        ORDER BY o.""createdAt"" ASC;
        ";

        using var connection = new NpgsqlConnection(_connectionString);

        var orderDictionary = new Dictionary<int, ActiveOrderDto>();

        connection.Query<ActiveOrderDto, ActiveOrderLineDto, ActiveOrderDto>(
            sql,
            (order, line) =>
            {
                if (!orderDictionary.TryGetValue(order.OrderId, out var existingOrder))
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
