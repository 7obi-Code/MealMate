using Dapper;
using DataAccess.Interfaces;
using DataAccess.Model;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace DataAccess.DAO
{
    public class KitchenStationDao : BaseDao, IFKitchenStationDao
    {
        public KitchenStationDao(string connectionString)
            : base(connectionString)
        {
        }

        // Opret automatisk manglende timeslots
        private void EnsureCapacitySlotsExist(
            int restaurantId,
            IDbConnection connection)
        {
            const string sql = """
                INSERT INTO mealmate_v1."StationCapacitySlot"
                    ("KitchenStationId", "StartTime", "ReservedQuantity")

                SELECT
                    station."KitchenStationId",
                    slot_time,
                    0

                FROM mealmate_v1."KitchenStation" AS station

                CROSS JOIN LATERAL generate_series(
                    date_trunc('day', NOW()),
                    NOW() + INTERVAL '8 hours',
                    make_interval(mins => station."IntervalMinutes")
                ) AS slot_time

                WHERE station."RestaurantId" = @RestaurantId
                AND slot_time >= NOW()

                ON CONFLICT ("KitchenStationId", "StartTime")
                DO NOTHING;
                """;

            connection.Execute(
                sql,
                new { RestaurantId = restaurantId });
        }

        // Hent restaurantens køkkenstationer og timeslots
        public List<KitchenStation> GetKitchenStationsByRestaurantId(
            int restaurantId)
        {
            using var connection = CreateConnection();
            connection.Open();

            // Sørg for, at fremtidige timeslots eksisterer
            EnsureCapacitySlotsExist(restaurantId, connection);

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
                    "StartTime" AS "StartTime",
                    "ReservedQuantity" AS "ReservedQuantity"
                FROM mealmate_v1."StationCapacitySlot"
                WHERE "KitchenStationId" = @KitchenStationId
                AND "StartTime" >= NOW()
                ORDER BY "StartTime";
                """;

            foreach (var station in stations)
            {
                station.CapacitySlots =
                    connection.Query<StationCapacitySlot>(
                        slotSql,
                        new { station.KitchenStationId }
                    ).ToList();
            }

            return stations;
        }

        // Reserver køkkenkapacitet med conditional update
        public bool ReserveCapacity(
            int slotId,
            int quantity,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            const string sql = """
                UPDATE mealmate_v1."StationCapacitySlot" AS slot

                SET "ReservedQuantity" =
                    slot."ReservedQuantity" + @Quantity

                FROM mealmate_v1."KitchenStation" AS station

                WHERE slot."KitchenStationId" =
                    station."KitchenStationId"

                AND slot."SlotId" = @SlotId

                AND @Quantity > 0

                AND slot."ReservedQuantity" + @Quantity
                    <= station."CapacityPerInterval";
                """;

            int affectedRows = connection.Execute(
                sql,
                new
                {
                    SlotId = slotId,
                    Quantity = quantity
                },
                transaction);

            return affectedRows == 1;
        }
    }
}