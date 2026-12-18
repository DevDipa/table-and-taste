
using System.ComponentModel.DataAnnotations;

namespace TableAndTaste.Web.Models.Contact;

public sealed class ReservationInquiryInput : IValidatableObject
{
    [Required]
    [StringLength(100)]
    [Display(Name = "Full name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(320)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [RegularExpression(
        @"^(?:(?:\+977|977)[ -]?)?9[6-8]\d{8}$",
        ErrorMessage = "Enter a valid Nepali mobile number, e.g. 9841234567 or +9779841234567.")]
    [StringLength(16)]
    [Display(Name = "Phone number")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Please enter the number of guests.")]
    [Range(1, 50, ErrorMessage = "Party size must be between 1 and 50.")]
    [Display(Name = "Party size")]
    public int? PartySize { get; set; }

    [Required(ErrorMessage = "Please select your preferred date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Preferred date")]
    public DateOnly? PreferredDate { get; set; }

    [Required(ErrorMessage = "Please select your preferred time.")]
    [DataType(DataType.Time)]
    [Display(Name = "Preferred time")]
    public TimeOnly? PreferredTime { get; set; }

    [StringLength(2000)]
    [Display(Name = "Message")]
    public string? Message { get; set; }

    // Honeypot: real users never fill this.
    [StringLength(100)]
    public string? Website { get; set; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        var nepalNow = DateTime.UtcNow.AddHours(5).AddMinutes(45);
        var nepalToday = DateOnly.FromDateTime(nepalNow);

        if (PreferredDate.HasValue &&
            PreferredDate.Value < nepalToday)
        {
            yield return new ValidationResult(
                "Reservation date cannot be in the past.",
                [nameof(PreferredDate)]);
        }

        if (PreferredDate == nepalToday &&
            PreferredTime.HasValue &&
            PreferredTime.Value < TimeOnly.FromDateTime(nepalNow))
        {
            yield return new ValidationResult(
                "For today's reservations, please select a future time.",
                [nameof(PreferredTime)]);
        }
    }
}
