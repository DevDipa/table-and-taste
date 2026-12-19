using System.ComponentModel.DataAnnotations;

namespace TableAndTaste.Web.Models.Account;

public sealed class AcceptInvitationViewModel
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [Display(Name = "Email address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your full name.")]
    [StringLength(200)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a password.")]
    [RegularExpression(@"^.{6,}$", ErrorMessage = "Use at least 6 characters.")]
    [StringLength(100, ErrorMessage = "Use no more than 100 characters.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Confirm your password.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public string BranchNames { get; set; } = string.Empty;

    public string OrganizationName { get; set; } = string.Empty;
}

