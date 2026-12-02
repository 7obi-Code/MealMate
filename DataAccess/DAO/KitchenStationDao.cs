using Dapper;
using DataAccess.Interfaces;
using DataAccess.Model;
using System.Collections.Generic;
using System.Linq;

namespace DataAccess.DAO
{
    public class KitchenStationDao : BaseDao, IFKitchenStationDao
    {
        public KitchenStationDao(string connectionString)
            : base(connectionString)
        {
        }

        public List<KitchenStation> GetKitchenStationsByRestaurantId(int restaurantId)
        {
            using var connection = CreateConnection();

            const string stationSql = """
                SELECT
                    "KitchenStationId" AS "KitchenStationId",
                    "RestaurantId" AS "RestaurantId",
                    "Name" AS "Name",
                    "CapacityPerInterval" AS "CapacityPerInterval",
                    "IntervalMinutes" AS "IntervalMinutes"
                FROM mealmate_v1."KitchenStation"
                WHERE "RestaurantId" = @RestaurantId;
                """;

            var stations = connection.Query<KitchenStation>(
                stationSql,
                new { RestaurantId = restaurantId }
            ).ToList();

            const string slotSql = """
                SELECT
                    "SlotId" AS "SlotId",
                    "KitchenStationId" AS "KitchenStationId",
                    "StartTime" AS "StartTime",
                    "ReservedQuantity" AS "ReservedQuantity"
                FROM mealmate_v1."StationCapacitySlot"
                WHERE "KitchenStationId" = @KitchenStationId
                AND "StartTime" >= NOW()
                ORDER BY "StartTime";
                """;

            foreach (var station in stations)
            {
                station.CapacitySlots = connection.Query<StationCapacitySlot>(
                    slotSql,
                    new { station.KitchenStationId }
                ).ToList();
            }

            return stations;
        }
    }
}