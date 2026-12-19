using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Admin;
using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Web.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = Permissions.Floor.Read)]
public class TablesController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly CurrentRestaurant _restaurant;
    private readonly BranchScopeService _branchScope;
    private readonly TableQrService _qrService;
    private readonly TableStatusService _tableStatusService;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;
    private readonly ILogger<TablesController> _logger;

    public TablesController(
        ApplicationDbContext dbContext,
        CurrentRestaurant restaurant,
        BranchScopeService branchScope,
        TableQrService qrService,
        TableStatusService tableStatusService,
        IAuthorizationService authorizationService,
        AuditLogService auditLog,
        ILogger<TablesController> logger)
    {
        _dbContext = dbContext;
        _restaurant = restaurant;
        _branchScope = branchScope;
        _qrService = qrService;
        _tableStatusService = tableStatusService;
        _authorizationService = authorizationService;
        _auditLog = auditLog;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;

        var tables = await _dbContext.DiningTables
            .Where(table => table.BranchId == branch.Id)
            .OrderBy(table => table.Zone)
            .ThenBy(table => table.Label)
            .Select(table => new TableRowViewModel
            {
                Id = table.Id,
                Label = table.Label,
                Zone = table.Zone,
                Seats = table.Seats,
                Status = table.Status,
                HasQr = table.QrTokenEncrypted != null
            })
            .ToListAsync(cancellationToken);

        var canManage = (await _authorizationService.AuthorizeAsync(
            User,
            Permissions.Floor.Manage)).Succeeded;

        return View(new TableIndexViewModel
        {
            Tables = tables,
            CanManage = canManage,
            BranchName = branch.Name,
            TotalSeats = tables.Sum(table => table.Seats),
            QrReadyCount = tables.Count(table => table.HasQr)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> Create(
        TableCreateViewModel model,
        CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;
        var label = model.Label.Trim();

        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(label))
        {
            TempData["TableError"] = "Enter a valid table label, zone, and seat count.";
            return RedirectToAction(nameof(Index));
        }

        var exists = await _dbContext.DiningTables.AnyAsync(
            table => table.BranchId == branch.Id && table.Label == label,
            cancellationToken);

        if (exists)
        {
            TempData["TableError"] = $"A table labelled {label} already exists in {branch.Name}.";
            return RedirectToAction(nameof(Index));
        }

        var table = new DiningTable
        {
            BranchId = branch.Id,
            Label = label,
            Zone = model.Zone.Trim(),
            Seats = model.Seats,
            Status = DiningTableStatus.Available
        };

        _dbContext.DiningTables.Add(table);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "floor.table.created",
            nameof(DiningTable),
            table.Id.ToString(),
            organizationId: organizationId,
            branchId: branch.Id,
            detailsJson: AuditDetails.Serialize(new { table.Label, table.Zone, table.Seats }),
            cancellationToken: cancellationToken);

        TempData["TableSuccess"] = $"Table {table.Label} added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (_, branch) = context.Value;

        var table = await _dbContext.DiningTables
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.BranchId == branch.Id,
                cancellationToken);

        if (table is null)
        {
            return NotFound();
        }

        return View(new TableEditViewModel
        {
            Id = table.Id,
            Label = table.Label,
            Zone = table.Zone,
            Seats = table.Seats,
            Status = table.Status
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> Edit(
        TableEditViewModel model,
        CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;
        var label = model.Label.Trim();

        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(label))
        {
            return View(model);
        }

        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.Id == model.Id && candidate.BranchId == branch.Id,
            cancellationToken);

        if (table is null)
        {
            return NotFound();
        }

        var duplicate = await _dbContext.DiningTables.AnyAsync(
            candidate => candidate.BranchId == branch.Id &&
                         candidate.Label == label &&
                         candidate.Id != table.Id,
            cancellationToken);

        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.Label), "Another table already uses this label.");
            return View(model);
        }

        var statusResult = await _tableStatusService.SetStatusAsync(
            model.Id,
            branch.Id,
            model.Status,
            cancellationToken);

        if (statusResult.Outcome == TableStatusOutcome.Rejected)
        {
            ModelState.AddModelError(nameof(model.Status), statusResult.Error ?? "Choose a valid status.");
            return View(model);
        }

        table.Label = label;
        table.Zone = model.Zone.Trim();
        table.Seats = model.Seats;

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "floor.table.updated",
            nameof(DiningTable),
            table.Id.ToString(),
            organizationId: organizationId,
            branchId: branch.Id,
            detailsJson: AuditDetails.Serialize(new { table.Label, table.Zone, table.Seats, table.Status }),
            cancellationToken: cancellationToken);

        TempData["TableSuccess"] = $"Table {table.Label} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> GenerateQr(Guid id, CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;

        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.Id == id && candidate.BranchId == branch.Id,
            cancellationToken);

        if (table is null)
        {
            return NotFound();
        }

        var token = _qrService.CreateToken();
        table.QrTokenHash = _qrService.Hash(token);
        table.QrTokenEncrypted = _qrService.Protect(token);
        table.QrGeneratedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditLog.LogAsync(
            HttpContext,
            "floor.table.qr.generated",
            nameof(DiningTable),
            table.Id.ToString(),
            organizationId: organizationId,
            branchId: branch.Id,
            detailsJson: AuditDetails.Serialize(new { table.Label }),
            cancellationToken: cancellationToken);

        return RedirectToAction(nameof(Qr), new { id = table.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> GenerateMissingQr(CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;

        var tables = await _dbContext.DiningTables
            .Where(table => table.BranchId == branch.Id && table.QrTokenEncrypted == null)
            .ToListAsync(cancellationToken);

        foreach (var table in tables)
        {
            var token = _qrService.CreateToken();
            table.QrTokenHash = _qrService.Hash(token);
            table.QrTokenEncrypted = _qrService.Protect(token);
            table.QrGeneratedAtUtc = DateTime.UtcNow;
        }

        if (tables.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            await _auditLog.LogAsync(
                HttpContext,
                "floor.table.qr.generated-bulk",
                nameof(DiningTable),
                null,
                organizationId: organizationId,
                branchId: branch.Id,
                detailsJson: AuditDetails.Serialize(new { count = tables.Count }),
                cancellationToken: cancellationToken);
        }

        TempData["TableSuccess"] = tables.Count == 0
            ? "Every table already has a QR code."
            : $"Generated QR codes for {tables.Count} table(s).";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> RegenerateAllQr(CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;

        var tables = await _dbContext.DiningTables
            .Where(table => table.BranchId == branch.Id)
            .ToListAsync(cancellationToken);

        foreach (var table in tables)
        {
            var token = _qrService.CreateToken();
            table.QrTokenHash = _qrService.Hash(token);
            table.QrTokenEncrypted = _qrService.Protect(token);
            table.QrGeneratedAtUtc = DateTime.UtcNow;
        }

        if (tables.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            await _auditLog.LogAsync(
                HttpContext,
                "floor.table.qr.regenerated-bulk",
                nameof(DiningTable),
                null,
                organizationId: organizationId,
                branchId: branch.Id,
                detailsJson: AuditDetails.Serialize(new { count = tables.Count }),
                cancellationToken: cancellationToken);
        }

        TempData["TableSuccess"] = tables.Count == 0
            ? "No tables to update."
            : $"Regenerated QR codes for {tables.Count} table(s). Print and replace the old cards.";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> LiveStatuses(CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (_, branch) = context.Value;

        var tables = await _dbContext.DiningTables
            .AsNoTracking()
            .Where(table => table.BranchId == branch.Id)
            .OrderBy(table => table.Label)
            .ToListAsync(cancellationToken);

        var activeOrders = await _dbContext.Orders
            .AsNoTracking()
            .Where(order => order.BranchId == branch.Id &&
                            order.DiningTableId != null &&
                            order.Status != OrderStatus.Completed &&
                            order.Status != OrderStatus.Cancelled)
            .Select(order => new { order.DiningTableId, order.OrderNumber })
            .ToListAsync(cancellationToken);

        var orderNumbers = activeOrders
            .GroupBy(order => order.DiningTableId!.Value)
            .ToDictionary(
                group => group.Key,
                group => (int?)group.Max(order => order.OrderNumber));

        return Json(tables.Select(table => new TableLiveStatus(
            table.Id,
            table.Status.ToString(),
            orderNumbers.TryGetValue(table.Id, out var number) ? number : null)));
    }

    [HttpGet]
    public async Task<IActionResult> Qr(Guid id, CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (_, branch) = context.Value;

        var table = await _dbContext.DiningTables
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.BranchId == branch.Id,
                cancellationToken);

        if (table is null)
        {
            return NotFound();
        }

        var token = _qrService.Unprotect(table.QrTokenEncrypted);
        if (token is null)
        {
            TempData["TableError"] = $"{table.Label} does not have a usable QR code. Generate a new one.";
            return RedirectToAction(nameof(Index));
        }

        return View(new TableQrViewModel
        {
            Id = table.Id,
            Label = table.Label,
            Zone = table.Zone,
            Seats = table.Seats,
            PublicUrl = _qrService.BuildPublicUrl(Request, token),
            IsLoopbackUrl = _qrService.UsesLoopbackBaseUrl(Request)
        });
    }

    [HttpGet]
    public async Task<IActionResult> QrImage(Guid id, CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (_, branch) = context.Value;

        var table = await _dbContext.DiningTables
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.Id == id && candidate.BranchId == branch.Id,
                cancellationToken);

        if (table is null)
        {
            return NotFound();
        }

        var token = _qrService.Unprotect(table.QrTokenEncrypted);
        if (token is null)
        {
            return NotFound();
        }

        var url = _qrService.BuildPublicUrl(Request, token);
        var png = _qrService.CreatePng(url);

        Response.Headers.CacheControl = "no-store";
        return File(png, "image/png");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Floor.Manage)]
    public async Task<IActionResult> SetStatus(
        Guid id,
        string status,
        CancellationToken cancellationToken)
    {
        var context = await ResolveContextAsync(cancellationToken);
        if (context is null)
        {
            return Forbid();
        }

        var (organizationId, branch) = context.Value;

        if (!Enum.TryParse<DiningTableStatus>(status, ignoreCase: true, out var parsedStatus))
        {
            TempData["TableError"] = "Choose a valid table status.";
            return RedirectToAction(nameof(Index));
        }

        var statusResult = await _tableStatusService.SetStatusAsync(
            id,
            branch.Id,
            parsedStatus,
            cancellationToken);

        if (statusResult.Outcome == TableStatusOutcome.NotFound)
        {
            return NotFound();
        }

        if (statusResult.Outcome == TableStatusOutcome.Rejected)
        {
            TempData["TableError"] = statusResult.Error ?? "Choose a valid table status.";
            return RedirectToAction(nameof(Index));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var table = statusResult.Table!;
        await _auditLog.LogAsync(
            HttpContext,
            "floor.table.status",
            nameof(DiningTable),
            table.Id.ToString(),
            organizationId: organizationId,
            branchId: branch.Id,
            detailsJson: AuditDetails.Serialize(new { table.Label, status = table.Status.ToString() }),
            cancellationToken: cancellationToken);

        return RedirectToAction(nameof(Index));
    }

    private async Task<(Guid OrganizationId, Branch Branch)?> ResolveContextAsync(
        CancellationToken cancellationToken)
    {
        var organizationId = await _restaurant.ResolveOrganizationIdAsync(User, cancellationToken);
        if (organizationId is null)
        {
            return null;
        }

        var branch = await _dbContext.Branches
            .Where(candidate => candidate.OrganizationId == organizationId)
            .OrderBy(candidate => candidate.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (branch is null || !_branchScope.CanAccessBranch(User, branch.Id))
        {
            return null;
        }

        return (organizationId.Value, branch);
    }
}

