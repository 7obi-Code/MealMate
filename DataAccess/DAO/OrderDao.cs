using Dapper;
using DataAccess.Interfaces;
using DataAccess.Model;
using System.Data;

namespace DataAccess.DAO
{
    public class OrderDao(
        string connectionString,
        IFCustomerDao customerDao)
        : BaseDao(connectionString), IFOrderDao
    {
        private readonly IFCustomerDao _customerDao = customerDao;

        public int CreateOrder(Order order, Customer? customer)
        {
            // Opret og åbn databaseforbindelse
            using var connection = CreateConnection();
            connection.Open();

            // Start databasetransaktion
            using var transaction = connection.BeginTransaction(
                IsolationLevel.ReadCommitted);

            try
            {
                // 1. Opret kunden, hvis kundeoplysninger er angivet
                if (customer != null)
                {
                    order.CustomerId = _customerDao.CreateCustomer(
                        customer,
                        connection,
                        transaction);
                }

                // 2. Opret ordren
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

                // 3. Opret ordrelinjerne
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

                // 4. Gennemfør transaktionen
                transaction.Commit();

                // Returner ID på den oprettede ordre
                return orderId;
            }
            catch
            {
                // Rul alle databaseændringer tilbage ved fejl
                transaction.Rollback();

                // Send den oprindelige exception videre
                throw;
            }
        }
    }
}