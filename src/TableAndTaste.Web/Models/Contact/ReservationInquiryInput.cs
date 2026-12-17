using System.ComponentModel.DataAnnotations;

namespace TableAndTaste.Web.Models.Contact;

public sealed class ReservationInquiryInput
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

    [Phone]
    [StringLength(30)]
    [Display(Name = "Phone number")]
    public string? Phone { get; set; }

    [Range(1, 50)]
    [Display(Name = "Party size")]
    public int? PartySize { get; set; }

    [StringLength(120)]
    [Display(Name = "Preferred date and time")]
    public string? PreferredTime { get; set; }

    [StringLength(2000)]
    [Display(Name = "Message")]
    public string? Message { get; set; }

    // Honeypot: real users never fill this.
    [StringLength(100)]
    public string? Website { get; set; }
}
