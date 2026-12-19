using System.ComponentModel.DataAnnotations;

namespace TableAndTaste.Web.Models.Admin;

public class MenuIndexViewModel
{
    public List<MenuCategoryViewModel> Categories { get; set; } = new();
    public int ItemCount { get; set; }
    public int UnavailableCount { get; set; }
    public int FeaturedCount { get; set; }
    public bool CanManage { get; set; }
}

public class MenuCategoryViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public List<MenuItemRowViewModel> Items { get; set; } = new();
}

public class MenuItemRowViewModel
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string? ImagePath { get; set; }
    public bool IsVegetarian { get; set; }
    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; }
    public bool IsAvailable { get; set; }
    public int SortOrder { get; set; }
}

public class MenuItemEditViewModel
{
    public Guid? Id { get; set; }

    [Required]
    public Guid CategoryId { get; set; }

    [Required(ErrorMessage = "Enter a short SKU.")]
    [StringLength(48)]
    [Display(Name = "SKU")]
    public string Sku { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the item name.")]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Required]
    [Range(0, 1000000, ErrorMessage = "Enter a valid price in NPR.")]
    [DataType(DataType.Currency)]
    public decimal Price { get; set; }

    [Range(0, 1000000, ErrorMessage = "Enter a valid cost.")]
    [DataType(DataType.Currency)]
    public decimal? Cost { get; set; }

    [StringLength(400)]
    [Display(Name = "Image path")]
    public string? ImagePath { get; set; }

    [Display(Name = "Upload photo")]
    public IFormFile? ImageUpload { get; set; }

    [Display(Name = "Remove current photo")]
    public bool RemoveImage { get; set; }

    [Display(Name = "Vegetarian")]
    public bool IsVegetarian { get; set; }

    [Display(Name = "Featured on home page")]
    public bool IsFeatured { get; set; }

    [Display(Name = "Available to order")]
    public bool IsAvailable { get; set; } = true;

    [Display(Name = "Active on menu")]
    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    public List<MenuCategoryOption> Categories { get; set; } = new();
    public List<ModifierGroupEditModel> ModifierGroups { get; set; } = new();
}

public class ModifierGroupEditModel
{
    public Guid? Id { get; set; }

    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Range(0, 20)]
    [Display(Name = "Min")]
    public int MinSelect { get; set; }

    [Range(0, 20)]
    [Display(Name = "Max")]
    public int MaxSelect { get; set; } = 1;

    [Display(Name = "Required")]
    public bool IsRequired { get; set; }

    public int SortOrder { get; set; }

    public List<ModifierOptionEditModel> Options { get; set; } = new();
}

public class ModifierOptionEditModel
{
    public Guid? Id { get; set; }

    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Range(-100000, 100000, ErrorMessage = "Enter a valid price delta.")]
    [Display(Name = "Price delta (Rs.)")]
    public decimal PriceDelta { get; set; }

    [Display(Name = "Default")]
    public bool IsDefault { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

public sealed record MenuCategoryOption(Guid Id, string Name);

public class CreateMenuCategoryViewModel
{
    [Required(ErrorMessage = "Enter a category name.")]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(600)]
    public string? Description { get; set; }
}

public class MenuCategoryEditViewModel
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = "Enter a category name.")]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [StringLength(600)]
    public string? Description { get; set; }

    [Range(0, 10000)]
    public int SortOrder { get; set; }

    [Display(Name = "Active on menu")]
    public bool IsActive { get; set; } = true;
}

