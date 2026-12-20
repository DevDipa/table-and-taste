using System.Security.Claims;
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
[Authorize(Policy = Permissions.Payments.Read)]
public class BillingController : Controller
{
    private readonly ApplicationDbContext _dbContext;
    private readonly StaffWorkspace _workspace;
    private readonly BillingService _billing;
    private readonly IAuthorizationService _authorizationService;
    private readonly AuditLogService _auditLog;

    public BillingController(
        ApplicationDbContext dbContext,
        StaffWorkspace workspace,
        BillingService billing,
        IAuthorizationService authorizationService,
        AuditLogService auditLog)
    {
        _dbContext = dbContext;
        _workspace = workspace;
        _billing = billing;
        _authorizationService = authorizationService;
        _auditLog = auditLog;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();

        var bills = await _dbContext.Bills
            .AsNoTracking()
            .Include(b => b.Order).ThenInclude(o => o.DiningTable)
            .Where(b => b.OrganizationId == ws.Organization.Id && b.BranchId == ws.Branch.Id)
            .OrderByDescending(b => b.CreatedAtUtc)
            .Take(100)
            .ToListAsync(cancellationToken);

        var (startUtc, endUtc) = RestaurantTime.TodayRangeUtc(ws.Organization.TimeZone);
        var canManage = (await _authorizationService.AuthorizeAsync(User, Permissions.Payments.Manage)).Succeeded;
        var canManagePolicy = User.IsInRole(Roles.RestaurantOwnerAdmin) &&
                              (await _authorizationService.AuthorizeAsync(User, Permissions.Organization.SettingsManage)).Succeeded;

        var model = new BillingIndexViewModel
        {
            BranchName = ws.Branch.Name,
            CanManage = canManage,
            CanManagePolicy = canManagePolicy,
            Currency = "Rs.",
            Bills = bills.Select(b => MapRow(b, ws.Organization.TimeZone)).ToList(),
            OpenCount = bills.Count(b => b.Status is BillStatus.Open or BillStatus.PartiallyPaid),
            PaidTodayCount = bills.Count(b => b.Status == BillStatus.Paid && b.SettledAtUtc >= startUtc && b.SettledAtUtc < endUtc),
            PaidTodayTotal = bills.Where(b => b.Status == BillStatus.Paid && b.SettledAtUtc >= startUtc && b.SettledAtUtc < endUtc).Sum(b => b.GrandTotal)
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken)
    {
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();
        var model = await LoadDetailsAsync(id, ws, cancellationToken);
        if (model is null) return NotFound();
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Payments.Manage)]
    public async Task<IActionResult> RecordPayment(RecordPaymentInput input, CancellationToken cancellationToken)
    {
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();

        var result = await _billing.RecordPaymentAsync(
            input.BillId, ws.Organization.Id, ws.Branch.Id,
            input.Method, input.Amount, input.CashReceived, input.Reference, input.Notes, input.IdempotencyKey,
            HttpContext, cancellationToken);

        TempData[result.Succeeded ? "BillingSuccess" : "BillingError"] = result.Succeeded
            ? "Payment recorded."
            : result.Error;
        return RedirectToAction(nameof(Details), new { id = input.BillId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Payments.Manage)]
    public async Task<IActionResult> ApplyDiscount(DiscountInput input, CancellationToken cancellationToken)
    {
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();

        var result = await _billing.ApplyDiscountAsync(input.BillId, ws.Organization.Id, ws.Branch.Id, input.DiscountAmount, HttpContext, cancellationToken);
        TempData[result.Succeeded ? "BillingSuccess" : "BillingError"] = result.Succeeded ? "Discount updated." : result.Error;
        return RedirectToAction(nameof(Details), new { id = input.BillId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Payments.Manage)]
    public async Task<IActionResult> Void(VoidBillInput input, CancellationToken cancellationToken)
    {
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();

        var result = await _billing.VoidBillAsync(input.BillId, ws.Organization.Id, ws.Branch.Id, input.Reason, HttpContext, cancellationToken);
        TempData[result.Succeeded ? "BillingSuccess" : "BillingError"] = result.Succeeded ? "Bill voided." : result.Error;
        return RedirectToAction(nameof(Details), new { id = input.BillId });
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken cancellationToken)
    {
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();
        var model = await LoadDetailsAsync(id, ws, cancellationToken);
        if (model is null) return NotFound();
        return View(model);
    }

    [HttpGet]
    [Authorize(Policy = Permissions.Organization.SettingsManage)]
    public async Task<IActionResult> Policy(CancellationToken cancellationToken)
    {
        if (!User.IsInRole(Roles.RestaurantOwnerAdmin)) return Forbid();
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();

        var policy = await _billing.GetOrCreatePolicyAsync(ws.Organization.Id, cancellationToken);
        return View(MapPolicy(policy));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = Permissions.Organization.SettingsManage)]
    public async Task<IActionResult> Policy(BillingPolicyViewModel model, CancellationToken cancellationToken)
    {
        if (!User.IsInRole(Roles.RestaurantOwnerAdmin)) return Forbid();
        var ws = await _workspace.ResolveAsync(User, cancellationToken);
        if (ws is null) return Forbid();
        if (!ModelState.IsValid) return View(model);

        var policy = await _billing.GetOrCreatePolicyAsync(ws.Organization.Id, cancellationToken);
        policy.TaxRate = 0m;
        policy.ServiceChargeRate = 0m;
        policy.TaxLabel = string.Empty;
        policy.ServiceChargeLabel = string.Empty;
        policy.PanVatNumber = null;
        policy.VatOffice = null;
        policy.ReceiptFooter = model.ReceiptFooter.Trim();
        policy.UpdatedAtUtc = DateTime.UtcNow;
        policy.UpdatedByUserId = GetUserId();

        _auditLog.StageLog(HttpContext, "billing.policy.updated", nameof(BillingPolicy), policy.Id.ToString(),
            organizationId: ws.Organization.Id,
            detailsJson: AuditDetails.Serialize(new { policy.ReceiptFooter }));
        await _dbContext.SaveChangesAsync(cancellationToken);
        TempData["BillingSuccess"] = "Billing policy updated. New bills will use these settings.";
        return RedirectToAction(nameof(Policy));
    }

    private async Task<BillDetailsViewModel?> LoadDetailsAsync(Guid id, StaffWorkspace.Workspace ws, CancellationToken cancellationToken)
    {
        var bill = await _dbContext.Bills
            .AsNoTracking()
            .Include(b => b.Order).ThenInclude(o => o.DiningTable)
            .Include(b => b.Lines)
            .Include(b => b.Payments)
            .Include(b => b.Refunds)
            .FirstOrDefaultAsync(b => b.Id == id && b.OrganizationId == ws.Organization.Id && b.BranchId == ws.Branch.Id, cancellationToken);
        if (bill is null) return null;

        var canManage = (await _authorizationService.AuthorizeAsync(User, Permissions.Payments.Manage)).Succeeded;
        var paid = BillingService.ConfirmedPaidAmount(bill);
        var due = BillingService.DueAmount(bill);
        var tz = ws.Organization.TimeZone;

        return new BillDetailsViewModel
        {
            Id = bill.Id,
            BillNumber = bill.BillNumber,
            OrderNumber = bill.Order?.OrderNumber ?? 0,
            OrderId = bill.OrderId,
            BranchName = ws.Branch.Name,
            OrganizationName = ws.Organization.Name,
            TableLabel = bill.Order?.DiningTable?.Label,
            GuestName = bill.Order?.GuestName,
            Status = bill.Status,
            StatusLabel = StatusLabel(bill.Status),
            StatusTone = StatusTone(bill.Status),
            Currency = "Rs.",
            Subtotal = bill.Subtotal,
            DiscountAmount = bill.DiscountAmount,
            GrandTotal = bill.GrandTotal,
            PaidAmount = paid,
            DueAmount = due,
            ChangeReturned = bill.Payments.Where(p => p.Status == PaymentStatus.Confirmed).Sum(p => p.ChangeReturned ?? 0),
            ReceiptFooter = bill.ReceiptFooter,
            CreatedLocal = RestaurantTime.ToLocal(bill.CreatedAtUtc, tz).ToString("MMM d, yyyy h:mm tt"),
            SettledLocal = bill.SettledAtUtc is null ? null : RestaurantTime.ToLocal(bill.SettledAtUtc.Value, tz).ToString("MMM d, yyyy h:mm tt"),
            VoidReason = bill.VoidReason,
            CanManage = canManage && bill.Status is BillStatus.Open or BillStatus.PartiallyPaid,
            Lines = bill.Lines.OrderBy(l => l.Name).Select(l => new BillLineViewModel
            {
                Name = l.Name,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                ModifierTotal = l.ModifierTotal,
                LineTotal = l.LineTotal,
                ModifierDetails = l.ModifierDetails,
                Notes = l.Notes
            }).ToList(),
            Payments = bill.Payments.OrderByDescending(p => p.ReceivedAtUtc).Select(p => new PaymentRowViewModel
            {
                ReceivedAtUtc = p.ReceivedAtUtc,
                ReceivedLocal = RestaurantTime.ToLocal(p.ReceivedAtUtc, tz).ToString("MMM d, yyyy h:mm tt"),
                Method = p.Method.ToString(),
                Status = p.Status.ToString(),
                Amount = p.Amount,
                Reference = p.TransactionReference,
                CashReceived = p.CashReceived,
                ChangeReturned = p.ChangeReturned
            }).ToList(),
            Payment = new RecordPaymentInput { BillId = bill.Id, Amount = due > 0 ? due : bill.GrandTotal, CashReceived = due > 0 ? due : bill.GrandTotal },
            Discount = new DiscountInput { BillId = bill.Id, DiscountAmount = bill.DiscountAmount }
        };
    }

    private static BillRowViewModel MapRow(Bill bill, string timeZone)
    {
        var due = BillingService.DueAmount(bill);
        return new BillRowViewModel
        {
            Id = bill.Id,
            BillNumber = bill.BillNumber,
            OrderNumber = bill.Order?.OrderNumber ?? 0,
            TableLabel = bill.Order?.DiningTable?.Label ?? "-",
            Status = bill.Status,
            StatusLabel = StatusLabel(bill.Status),
            StatusTone = StatusTone(bill.Status),
            GrandTotal = bill.GrandTotal,
            DueAmount = due,
            CreatedLocal = RestaurantTime.ToLocal(bill.CreatedAtUtc, timeZone).ToString("MMM d, h:mm tt")
        };
    }

    private static BillingPolicyViewModel MapPolicy(BillingPolicy policy) => new()
    {
        ReceiptFooter = policy.ReceiptFooter
    };

    private static string StatusLabel(BillStatus status) => status switch
    {
        BillStatus.Open => "Open",
        BillStatus.PartiallyPaid => "Partially paid",
        BillStatus.Paid => "Paid",
        BillStatus.Voided => "Voided",
        _ => status.ToString()
    };

    private static string StatusTone(BillStatus status) => status switch
    {
        BillStatus.Open => "bg-orange-lt",
        BillStatus.PartiallyPaid => "bg-yellow-lt",
        BillStatus.Paid => "bg-success-lt",
        BillStatus.Voided => "bg-secondary-lt",
        _ => "bg-secondary-lt"
    };

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static string? TrimOrNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
