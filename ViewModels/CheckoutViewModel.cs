using System.ComponentModel.DataAnnotations;

namespace ECommerceApp.ViewModels;

public class CheckoutViewModel
{
    [Required, MaxLength(100)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    [Display(Name = "Address")]
    public string AddressLine1 { get; set; } = string.Empty;

    [MaxLength(200)]
    [Display(Name = "Address Line 2 (optional)")]
    public string? AddressLine2 { get; set; }

    [Required, MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    [Display(Name = "State / Region")]
    public string StateRegion { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Display(Name = "Postal Code")]
    public string PostalCode { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string Country { get; set; } = "Egypt";

    [Phone, MaxLength(30)]
    [Display(Name = "Phone (optional)")]
    public string? Phone { get; set; }

    // Cart summary (read-only, populated by controller)
    public CartViewModel? Cart { get; set; }

    public string FormattedAddress =>
        $"{FullName}, {AddressLine1}" +
        (string.IsNullOrEmpty(AddressLine2) ? "" : $", {AddressLine2}") +
        $", {City}, {StateRegion} {PostalCode}, {Country}" +
        (string.IsNullOrEmpty(Phone) ? "" : $" | Tel: {Phone}");
}
