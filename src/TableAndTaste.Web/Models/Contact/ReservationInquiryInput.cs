
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace TableAndTaste.Web.Models.Contact;

public sealed class ReservationInquiryInput : IValidatableObject
{
    [Required]
    [Display(Name = "Branch")]
    public Guid? BranchId { get; set; }

    [Required]
    [StringLength(100)]
    [Display(Name = "Full name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(320)]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Phone]
    [StringLength(30)]
    [RegularExpression(
        @"^\+?[0-9\s\-\(\)]{7,20}$",
        ErrorMessage = "Enter a valid phone number.")]
    [Display(Name = "Phone number (optional)")]
    public string? Phone { get; set; }

    [Required]
    [Range(1, 50)]
    [Display(Name = "Party size")]
    public int? PartySize { get; set; }

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Preferred date")]
    public DateOnly? PreferredDate { get; set; }

    [Required]
    [DataType(DataType.Time)]
    [Display(Name = "Preferred time")]
    public TimeOnly? PreferredTime { get; set; }

    [StringLength(120)]
    [Display(Name = "Occasion (optional)")]
    public string? Occasion { get; set; }

    [StringLength(2000)]
    [Display(Name = "Notes for the team")]
    public string? Message { get; set; }

    // Honeypot: real users never fill this.
    [StringLength(100)]
    public string? Website { get; set; }

    public IReadOnlyList<SelectListItem> BranchOptions { get; set; }
        = Array.Empty<SelectListItem>();

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (PreferredDate.HasValue && PreferredTime.HasValue)
        {
            var requestedDateTime = PreferredDate.Value.ToDateTime(
                PreferredTime.Value);

            if (requestedDateTime < DateTime.Now)
            {
                yield return new ValidationResult(
                    "Please choose a future date and time.",
                    new[]
                    {
                        nameof(PreferredDate),
                        nameof(PreferredTime)
                    });
            }
        }
    }
}
