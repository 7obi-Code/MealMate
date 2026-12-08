using BusinessLogic.Interfaces;
using DataAccess.Interfaces;
using DataAccess.Model;
using DataAccess.Enums;
using System.ComponentModel.DataAnnotations;
using PhoneNumbers;

namespace BusinessLogic.Services
{
    public class OrderService(
        IFOrderDao orderDao,
        IFCustomerDao customerDao,
        IFRestaurantDao restaurantDao,
        IFKitchenStationDao kitchenStationDao,
        IFPickupTimeService pickupTimeService)
        : IFOrderService
    {
        private readonly IFOrderDao _orderDao = orderDao;
        private readonly IFCustomerDao _customerDao = customerDao;
        private readonly IFRestaurantDao _restaurantDao = restaurantDao;
        private readonly IFKitchenStationDao _kitchenStationDao = kitchenStationDao;
        private readonly IFPickupTimeService _pickupTimeService = pickupTimeService;

        public int CreateOrder(Order order, Customer? customer)
        {
            // 1. Valider ordren
            ArgumentNullException.ThrowIfNull(order);

            if (order.OrderLines == null || order.OrderLines.Count == 0)
            {
                throw new ArgumentException(
                    "Ordren skal indeholde mindst én ordrelinje.");
            }

            if (order.OrderLines.Any(line => line == null || line.Quantity <= 0))
            {
                throw new ArgumentException(
                    "Antallet af madvarer skal være større end 0.");
            }

            if (order.RestaurantId <= 0)
            {
                throw new ArgumentException(
                    "Ordren skal være tilknyttet en restaurant.");
            }

            // 2. Valider kundeoplysninger
            if (!Enum.IsDefined(order.OrderType))
            {
                throw new ArgumentException("Ugyldig ordretype.");
            }

            if (order.OrderType == OrderType.Online && customer == null)
            {
                throw new ArgumentException(
                    "En onlinebestilling kræver kundeoplysninger.");
            }

            if (customer != null)
            {
                if (string.IsNullOrWhiteSpace(customer.FirstName))
                {
                    throw new ArgumentException("Fornavn skal angives.");
                }

                if (string.IsNullOrWhiteSpace(customer.LastName))
                {
                    throw new ArgumentException("Efternavn skal angives.");
                }

                if (string.IsNullOrWhiteSpace(customer.Email))
                {
                    throw new ArgumentException("E-mail skal angives.");
                }

                if (!new EmailAddressAttribute().IsValid(customer.Email))
                {
                    throw new ArgumentException(
                        "Indtast en gyldig e-mailadresse.");
                }

                if (string.IsNullOrWhiteSpace(customer.PhoneNumber))
                {
                    throw new ArgumentException(
                        "Telefonnummer skal angives.");
                }

                // Valider og formater telefonnummer
                var phoneUtil = PhoneNumberUtil.GetInstance();

                try
                {
                    var phoneNumber = phoneUtil.Parse(
                        customer.PhoneNumber, null);

                    if (!phoneUtil.IsValidNumber(phoneNumber))
                    {
                        throw new ArgumentException(
                            "Indtast et gyldigt telefonnummer.");
                    }

                    customer.PhoneNumber = phoneUtil.Format(
                        phoneNumber, PhoneNumberFormat.E164);
                }
                catch (NumberParseException)
                {
                    throw new ArgumentException(
                        "Telefonnummeret har et ugyldigt format.");
                }

                // Kontroller længden på kundeoplysninger
                if (customer.FirstName.Length > 100)
                {
                    throw new ArgumentException(
                        "Fornavn må maksimalt indeholde 100 tegn.");
                }

                if (customer.LastName.Length > 100)
                {
                    throw new ArgumentException(
                        "Efternavn må maksimalt indeholde 100 tegn.");
                }

                if (customer.Email.Length > 254)
                {
                    throw new ArgumentException(
                        "E-mail må maksimalt indeholde 254 tegn.");
                }

                // Valider kundens postnummer
                if (customer.PostalCode != null)
                {
                    var postalCode = _customerDao.GetPostalCodeByCode(
                        customer.PostalCode.Code);

                    if (postalCode == null)
                    {
                        throw new ArgumentException(
                            "Postnummeret findes ikke.");
                    }

                    customer.PostalCode = postalCode;
                }
            }

            // 3. Kontroller restaurant og madvarer
            var restaurant = _restaurantDao.GetRestaurantMenuById(
                order.RestaurantId);

            if (restaurant == null)
            {
                throw new ArgumentException(
                    "Restauranten findes ikke.");
            }

            if (order.OrderType == OrderType.Online &&
                !restaurant.IsAcceptingOrders)
            {
                throw new ArgumentException(
                    "Restauranten modtager ikke onlinebestillinger i øjeblikket.");
            }

            var availableFoodItems = restaurant.Menus
                .Where(menu => menu.IsActive)
                .SelectMany(menu => menu.Categories)
                .SelectMany(category => category.FoodItems)
                .Where(item => item.IsAvailable)
                .ToList();

            foreach (var orderLine in order.OrderLines)
            {
                var foodItem = availableFoodItems.FirstOrDefault(
                    item => item.FoodItemId == orderLine.FoodItemId);

                if (foodItem == null)
                {
                    throw new ArgumentException(
                        "En af de bestilte madvarer er ikke længere tilgængelig.");
                }

                // Tilknyt den validerede madvare fra databasen
                orderLine.FoodItem = foodItem;

                var currentPrice = foodItem.Prices
                    .Where(price => price.ValidFrom <= DateTime.UtcNow)
                    .OrderByDescending(price => price.ValidFrom)
                    .FirstOrDefault();

                if (currentPrice == null)
                {
                    throw new ArgumentException(
                        "Madvaren har ingen tilgængelig pris.");
                }

                if (orderLine.UnitPrice != currentPrice.Amount)
                {
                    throw new ArgumentException(
                        $"Prisen på {foodItem.Name} stemmer ikke overens med den aktuelle pris.");
                }

                orderLine.UnitPrice = currentPrice.Amount;

                orderLine.SubTotal =
                    orderLine.UnitPrice * orderLine.Quantity;
            }

            // 4. Beregn ordrens samlede pris
            order.Total = order.OrderLines.Sum(
                line => line.SubTotal);

            // 5. Fastlæg ordrestatus og oprettelsestidspunkt
            order.CreatedAt = DateTime.UtcNow;
            order.OrderStatus = OrderStatus.Confirmed;

            // 6. Valider afhentningstidspunkt
            if (order.OrderType == OrderType.Online)
            {
                if (!order.RequestedPickupTime.HasValue)
                {
                    throw new ArgumentException(
                        "Der skal vælges et afhentningstidspunkt.");
                }

                if (order.RequestedPickupTime.Value.Kind
                    == DateTimeKind.Unspecified)
                {
                    throw new ArgumentException(
                        "Afhentningstidspunktet mangler tidszone.");
                }

                order.RequestedPickupTime =
                    order.RequestedPickupTime.Value.ToUniversalTime();

                if (order.RequestedPickupTime.Value <= order.CreatedAt)
                {
                    throw new ArgumentException(
                        "Afhentningstidspunktet skal ligge i fremtiden.");
                }
            }
            else
            {
                // Fysiske ordrer har ikke et valgt afhentningstidspunkt
                order.RequestedPickupTime = null;
            }

            // 7. Hent køkkenstationer og timeslots
            var kitchenStations = _kitchenStationDao
                .GetKitchenStationsByRestaurantId(order.RestaurantId);

            // Alle madvarer skal optage køkkenkapacitet
            if (order.OrderLines.Any(
                line => !line.FoodItem.KitchenStationId.HasValue))
            {
                throw new InvalidOperationException(
                    "En madvare mangler en tilknyttet køkkenstation.");
            }

            // 8. Gruppér ordrelinjer efter køkkenstation
            var stationGroups = order.OrderLines
                .GroupBy(line => line.FoodItem.KitchenStationId.Value)
                .ToList();

            // Key = SlotId, Value = antal kapacitetsenheder
            var capacityReservations = new Dictionary<int, int>();

            DateTime estimatedReadyTime = order.CreatedAt;

            // 9. Beregn kapacitetsreservationer
            foreach (var stationGroup in stationGroups)
            {
                var station = kitchenStations.FirstOrDefault(
                    station => station.KitchenStationId == stationGroup.Key);

                if (station == null)
                {
                    throw new InvalidOperationException(
                        "Den tilhørende køkkenstation findes ikke.");
                }

                int totalQuantity = stationGroup.Sum(
                    line => line.Quantity);

                // Onlineordrer beregnes baglæns fra afhentning.
                // Fysiske ordrer beregnes fremad fra oprettelse.
                var slotAssignment = _pickupTimeService
                    .CalculateSlotAssignment(
                        station,
                        totalQuantity,
                        order.CreatedAt,
                        order.RequestedPickupTime);

                foreach (var assignment in slotAssignment)
                {
                    var slot = station.CapacitySlots.FirstOrDefault(
                        slot => slot.StartTime == assignment.Key);

                    if (slot == null)
                    {
                        throw new InvalidOperationException(
                            "Det tildelte timeslot findes ikke.");
                    }

                    // Gem SlotId og den nødvendige kapacitet
                    capacityReservations.Add(
                        slot.SlotId,
                        assignment.Value);

                    DateTime slotEndTime = slot.StartTime
                        .AddMinutes(station.IntervalMinutes);

                    if (slotEndTime > estimatedReadyTime)
                    {
                        estimatedReadyTime = slotEndTime;
                    }
                }
            }

            // 10. Fastlæg estimeret færdiggørelsestidspunkt
            order.EstimatedReadyTime = estimatedReadyTime;

            // 11. Gem ordre og reserver kapacitet i samme transaktion
            return _orderDao.CreateOrder(
                order,
                customer,
                capacityReservations);
        }
    }
}