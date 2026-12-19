using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = Permissions.Organization.SettingsManage)]
public class MasterDataController : Controller
{
    private readonly MasterDataImporter _importer;
    private readonly CurrentRestaurant _restaurant;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<MasterDataController> _logger;

    public MasterDataController(
        MasterDataImporter importer,
        CurrentRestaurant restaurant,
        AuditLogService auditLog,
        ILogger<MasterDataController> logger)
    {
        _importer = importer;
        _restaurant = restaurant;
        _auditLog = auditLog;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new MasterDataViewModel
        {
            CanImport = true,
            FileModifiedUtc = System.IO.File.Exists(_importer.MasterDataPath)
                ? System.IO.File.GetLastWriteTimeUtc(_importer.MasterDataPath)
                : null
        };

        try
        {
            model.Preview = await _importer.PreviewAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            model.Error = exception.Message;
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return Forbid();
        }

        try
        {
            var result = await _importer.ImportAsync(cancellationToken);

            await _auditLog.LogAsync(
                HttpContext,
                "masterdata.imported",
                "MasterData",
                null,
                organizationId: organizationId,
                detailsJson: AuditDetails.Serialize(new
                {
                    result.CategoriesCreated,
                    result.CategoriesUpdated,
                    result.ItemsCreated,
                    result.ItemsUpdated,
                    result.TablesCreated,
                    result.TablesUpdated,
                    result.ModifierGroupsCreated,
                    result.ModifierGroupsUpdated
                }),
                cancellationToken: cancellationToken);

            _logger.LogInformation("Master data imported by {UserId}: {Summary}", User.Identity?.Name, result);
            TempData["MasterDataSuccess"] = $"Master data imported. {result}";
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Master data import failed.");
            TempData["MasterDataError"] = exception.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}

