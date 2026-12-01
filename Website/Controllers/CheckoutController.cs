
using Microsoft.AspNetCore.Mvc;
using Website.Models;
using Website.Extensions;
using PhoneNumbers;
using APIClient;
using System.Text.RegularExpressions;
using Contracts.Requests;

namespace Website.Controllers
{
    public class CheckoutController : Controller
    {
        private const string CartSessionKey = "MealMateCart";
        private const string SelectedPickupTimeSessionKey = "MealMateSelectedPickupTime";

        private readonly CustomerApiClient _customerApiClient;
        private readonly OrderApiClient _orderApiClient;

        public CheckoutController(
            CustomerApiClient customerApiClient,
            OrderApiClient orderApiClient)
        {
            _customerApiClient = customerApiClient;
            _orderApiClient = orderApiClient;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var cart = HttpContext.Session
                .GetObject<List<CartItem>>(CartSessionKey) ?? new();

            if (cart.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            // Hent det valgte afhentningstidspunkt fra sessionen.
            var selectedPickupTime = HttpContext.Session
                .GetObject<DateTime?>(SelectedPickupTimeSessionKey);

            var model = new CheckoutViewModel
            {
                CartItems = cart,
                PickupTime = selectedPickupTime
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Index(CheckoutViewModel model)
        {
            // Hent indkøbskurven fra Session
            var cart = HttpContext.Session
                .GetObject<List<CartItem>>(CartSessionKey) ?? new();
            var selectedPickupTime = HttpContext.Session.GetObject<DateTime?>(SelectedPickupTimeSessionKey);

            // Brug altid tidspunktet fra sessionen – ikke en værdi sendt fra browseren.
            model.PickupTime = selectedPickupTime;

            if (model.PickupTime == null)
            {
                ModelState.AddModelError(
                    nameof(model.PickupTime),
                    "Du skal vælge et afhentningstidspunkt.");
            }

            // Kunden må ikke fortsætte med en tom kurv
            if (cart.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            // Genskab kurvens varer i ViewModel
            model.CartItems = cart;

            // Valider telefonnummer
            if (!string.IsNullOrWhiteSpace(model.PhoneNumber))
            {
                var phoneUtil = PhoneNumberUtil.GetInstance();

                // Oversæt landekode til region
                string? region = model.CountryCode switch
                {
                    "+45" => "DK",
                    "+49" => "DE",
                    "+46" => "SE",
                    "+47" => "NO",
                    "+44" => "GB",
                    _ => null
                };

                if (region == null)
                {
                    ModelState.AddModelError(
                        nameof(model.CountryCode),
                        "Vælg en gyldig landekode.");
                }
                else
                {
                    try
                    {
                        var phoneNumber = phoneUtil.Parse(
                            model.PhoneNumber, region);

                        if (!phoneUtil.IsValidNumberForRegion(
                            phoneNumber, region))
                        {
                            ModelState.AddModelError(
                                nameof(model.PhoneNumber),
                                "Indtast et gyldigt telefonnummer.");
                        }
                        else
                        {
                            // Gem telefonnummer i E.164-format
                            model.PhoneNumber = phoneUtil.Format(
                                phoneNumber,
                                PhoneNumberFormat.E164);
                        }
                    }
                    catch (NumberParseException)
                    {
                        ModelState.AddModelError(
                            nameof(model.PhoneNumber),
                            "Telefonnummeret har et ugyldigt format.");
                    }
                }
            }

            // Valider postnummer på serversiden
            if (!string.IsNullOrWhiteSpace(model.PostalCode)
                && Regex.IsMatch(model.PostalCode, @"^[0-9]{4}$"))
            {
                try
                {
                    var postalCode = _customerApiClient
                        .GetPostalCodeByCode(model.PostalCode);

                    if (postalCode == null)
                    {
                        ModelState.AddModelError(
                            nameof(model.PostalCode),
                            "Postnummeret findes ikke.");
                    }
                }
                catch (Exception)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Postnummeret kunne ikke kontrolleres. Prøv igen senere.");
                }
            }

            // Kontroller kundens oplysninger
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Opret request med ordre- og kundeoplysninger
            var orderRequest = new CreateOrderRequest
            {
                RestaurantId = cart.First().RestaurantId,
                RequestedPickupTime = model.PickupTime,

                // Map kundeoplysninger til DTO
                Customer = new CreateCustomerRequest
                {
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    Email = model.Email,
                    PhoneNumber = model.PhoneNumber,
                    PostalCode = model.PostalCode
                },

                // Map indkøbskurvens varer til ordrelinje-DTO'er
                OrderLines = cart.Select(item =>
                    new CreateOrderLineRequest
                    {
                        FoodItemId = item.FoodItemId,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice
                    }).ToList()
            };

            try
            {
                // Send bestillingen til REST API
                var response = _orderApiClient.CreateOrder(orderRequest);

                // Tøm først indkøbskurven, når ordren er oprettet
                HttpContext.Session.Remove(CartSessionKey);
                HttpContext.Session.Remove(SelectedPickupTimeSessionKey);

                // Send kunden videre til ordrebekræftelsen
                return RedirectToAction(
                    nameof(Confirmation),
                    new { orderId = response.OrderId });
            }
            catch (ArgumentException ex)
            {
                // Vis valideringsfejl fra REST API
                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (Exception)
            {
                // Håndter tekniske fejl
                ModelState.AddModelError(
                    string.Empty,
                    "Der opstod en fejl ved oprettelse af ordren.");
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult Confirmation(int orderId)
        {
            return View(orderId);
        }

        // Kontroller postnummer uden at indsende formularen
        [HttpGet]
        public IActionResult ValidatePostalCode(string? postalCode)
        {
            // Postnummer er valgfrit
            if (string.IsNullOrWhiteSpace(postalCode))
            {
                return Json(new { valid = true });
            }

            // Kontroller formatet
            if (!Regex.IsMatch(postalCode, @"^[0-9]{4}$"))
            {
                return Json(new
                {
                    valid = false,
                    message = "Postnummeret skal bestå af 4 cifre."
                });
            }

            try
            {
                // Slå postnummeret op gennem CustomerApiClient
                var result = _customerApiClient
                    .GetPostalCodeByCode(postalCode);

                if (result == null)
                {
                    return Json(new
                    {
                        valid = false,
                        message = "Postnummeret findes ikke."
                    });
                }

                return Json(new { valid = true });
            }
            catch (Exception)
            {
                return StatusCode(503, new
                {
                    message = "Postnummeret kunne ikke kontrolleres. Prøv igen senere."
                });
            }
        }
    }
}
