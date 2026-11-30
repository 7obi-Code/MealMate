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
     IFRestaurantDao restaurantDao)
     : IFOrderService
    {
        private readonly IFOrderDao _orderDao = orderDao;
        private readonly IFCustomerDao _customerDao = customerDao;
        private readonly IFRestaurantDao _restaurantDao = restaurantDao;

        public int CreateOrder(Order order, Customer? customer)
        {
            // 1. Valider ordren
            ArgumentNullException.ThrowIfNull(order);

            if (order.OrderLines == null || order.OrderLines.Count == 0)
            {
                throw new ArgumentException(
                    "Ordren skal indeholde mindst én ordrelinje.");
            }

            if(order.OrderLines.Any(line => line == null || line.Quantity <= 0))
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
            // Kontroller, om ordretypen er gyldig
            if (!Enum.IsDefined(order.OrderType))
            {
                throw new ArgumentException("Ugyldig ordretype.");
            }

            // Onlinebestillinger kræver kundeoplysninger
            if (order.OrderType == OrderType.Online && customer == null)
            {
                throw new ArgumentException(
                    "En onlinebestilling kræver kundeoplysninger.");
            }
            // Valider kundeoplysninger, hvis en kunde er tilknyttet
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

                if (!new EmailAddressAttribute().IsValid(customer.Email)) //Validerer om emailen har korrekt format (ikke om den eksisterer)
                {
                    throw new ArgumentException(
                        "Indtast en gyldig e-mailadresse.");
                }

                if (string.IsNullOrWhiteSpace(customer.PhoneNumber))
                {
                    throw new ArgumentException("Telefonnummer skal angives.");
                }

                // Valider og formater telefonnummer
                var phoneUtil = PhoneNumberUtil.GetInstance();

                try
                {
                    var phoneNumber = phoneUtil.Parse(customer.PhoneNumber, null);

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

                // Valider kundens postnummer, hvis det er angivet
                if (customer.PostalCode != null)
                {
                    var postalCode = _customerDao.GetPostalCodeByCode(
                        customer.PostalCode.Code);

                    if (postalCode == null)
                    {
                        throw new ArgumentException("Postnummeret findes ikke.");
                    }

                    // Tilknyt postnummerobjektet fra databasen
                    customer.PostalCode = postalCode;
                }
            }

            // 3. Kontroller restaurant og madvarer
            // Hent restauranten med tilhørende menukort
            var restaurant = _restaurantDao.GetRestaurantMenuById(
                order.RestaurantId);

            // Kontroller, om restauranten eksisterer
            if (restaurant == null)
            {
                throw new ArgumentException("Restauranten findes ikke.");
            }

            // Kontroller, om restauranten modtager bestillinger
            if (!restaurant.IsAcceptingOrders)
            {
                throw new ArgumentException(
                    "Restauranten modtager ikke bestillinger i øjeblikket.");
            }

            // Hent alle tilgængelige madvarer fra restaurantens aktive menukort
            var availableFoodItems = restaurant.Menus
                .Where(menu => menu.IsActive)
                .SelectMany(menu => menu.Categories)
                .SelectMany(category => category.FoodItems)
                .Where(item => item.IsAvailable)
                .ToList();

            // Kontroller alle ordrelinjer
            foreach (var orderLine in order.OrderLines)
            {
                var foodItem = availableFoodItems.FirstOrDefault(
                    item => item.FoodItemId == orderLine.FoodItemId);

                if (foodItem == null)
                {
                    throw new ArgumentException(
                        "En af de bestilte madvarer er ikke længere tilgængelig.");
                }

                // Hent madvarens aktuelle pris
                var currentPrice = foodItem.Prices
                    .Where(price => price.ValidFrom <= DateTime.UtcNow)
                    .OrderByDescending(price => price.ValidFrom)
                    .FirstOrDefault();

                if (currentPrice == null)
                {
                    throw new ArgumentException(
                        "Madvaren har ingen tilgængelig pris.");
                }

                // Kontroller, at prisen matcher prisen i databasen
                if (orderLine.UnitPrice != currentPrice.Amount)
                {
                    throw new ArgumentException(
                        $"Prisen på {foodItem.Name} stemmer ikke overens med den aktuelle pris.");
                }

                // Anvend den verificerede pris fra databasen
                orderLine.UnitPrice = currentPrice.Amount;

                // Beregn ordrelinjens subtotal
                orderLine.SubTotal = orderLine.UnitPrice * orderLine.Quantity;
            }

            // 4. Beregn ordrens samlede pris
            order.Total = order.OrderLines.Sum(line => line.SubTotal);

            // 5. Fastlæg ordrestatus og oprettelsestidspunkt
            order.CreatedAt = DateTime.UtcNow;
            order.OrderStatus = OrderStatus.Confirmed;

            // 6. Gem den validerede ordre med tilhørende kunde
            return _orderDao.CreateOrder(order, customer);
        }
    }
}