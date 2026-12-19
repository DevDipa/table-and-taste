namespace TableAndTaste.Web.Models;

public class HomePageViewModel
{
    public string BrandName { get; set; } = "Table & Taste";
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
    public List<FeaturedMenuItemViewModel> FeaturedItems { get; set; } = new();
}

public class FeaturedMenuItemViewModel
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? ImagePath { get; set; }
    public bool IsVegetarian { get; set; }
}

