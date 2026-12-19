using System.ComponentModel.DataAnnotations;

namespace TableAndTaste.Web.Models.Contact;

public sealed class ContactInquiryInput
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

    [Required]
    [StringLength(2000)]
    [Display(Name = "Message")]
    public string Message { get; set; } = string.Empty;

    [StringLength(100)]
    public string? Website { get; set; }
}

