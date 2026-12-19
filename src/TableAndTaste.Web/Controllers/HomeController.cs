using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models;

namespace TableAndTaste.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _dbContext;

    public HomeController(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var organization = await _dbContext.RestaurantOrganizations
            .AsNoTracking()
            .OrderBy(candidate => candidate.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var model = new HomePageViewModel
        {
            ContactEmail = "tableandtaste.local@gmail.com",
            ContactPhone = "9749211035"
        };

        if (organization is not null)
        {
            model.BrandName = organization.BrandName ?? "Table & Taste";
            model.Address = organization.Address;

            model.FeaturedItems = await _dbContext.MenuItems
                .AsNoTracking()
                .Where(item => item.OrganizationId == organization.Id &&
                               item.IsActive &&
                               item.IsAvailable &&
                               item.IsFeatured &&
                               item.Category.IsActive)
                .OrderBy(item => item.Category.SortOrder)
                .ThenBy(item => item.SortOrder)
                .ThenBy(item => item.Name)
                .Take(3)
                .Select(item => new FeaturedMenuItemViewModel
                {
                    Name = item.Name,
                    Description = item.Description,
                    Price = item.Price,
                    CategoryName = item.Category.Name,
                    ImagePath = item.ImagePath,
                    IsVegetarian = item.IsVegetarian
                })
                .ToListAsync(cancellationToken);
        }

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}

