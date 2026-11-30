
using System.ComponentModel.DataAnnotations;

namespace Website.Models
{
    public class CheckoutViewModel
    {
        [Required(ErrorMessage = "Indtast dit fornavn.")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Indtast dit efternavn.")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Indtast din e-mailadresse.")]
        [EmailAddress(ErrorMessage = "Indtast en gyldig e-mailadresse.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Indtast dit   telefonnummer.")]
        public string PhoneNumber { get; set; } = string.Empty;

        // International landekode
        public string CountryCode { get; set; } = "+45";

        [StringLength(4, MinimumLength = 4,
    ErrorMessage = "Postnummeret skal bestå af 4 cifre.")]
        [RegularExpression(@"^[0-9]{4}$",
    ErrorMessage = "Indtast et gyldigt dansk postnummer.")]
        public string? PostalCode { get; set; }

        public DateTime? PickupTime { get; set; }

        public List<CartItem> CartItems { get; set; } = new();
    }
}
