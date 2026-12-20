using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed record BillingResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public Guid? BillId { get; init; }
    public int? BillSequence { get; init; }

    public static BillingResult Success(Guid billId, int? sequence = null)
        => new() { Succeeded = true, BillId = billId, BillSequence = sequence };

    public static BillingResult Failure(string error) => new() { Succeeded = false, Error = error };
}

public sealed class BillingService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly AuditLogService _auditLog;
    private readonly IAuthorizationService _authorizationService;
    private readonly TableStatusService _tableStatusService;

    public BillingService(
        ApplicationDbContext dbContext,
        AuditLogService auditLog,
        IAuthorizationService authorizationService,
        TableStatusService tableStatusService)
    {
        _dbContext = dbContext;
        _auditLog = auditLog;
        _authorizationService = authorizationService;
        _tableStatusService = tableStatusService;
    }

    public async Task<BillingResult> CreateOrGetBillForOrderAsync(
        Guid orderId,
        Guid organizationId,
        Guid branchId,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!(await _authorizationService.AuthorizeAsync(httpContext.User, Permissions.Orders.Update)).Succeeded)
        {
            return BillingResult.Failure("You are not allowed to send orders to billing.");
        }

        var existing = await _dbContext.Bills
            .AsNoTracking()
            .Where(b => b.OrderId == orderId && b.OrganizationId == organizationId && b.BranchId == branchId)
            .Select(b => new { b.Id, b.Sequence })
            .FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            return BillingResult.Success(existing.Id, existing.Sequence);
        }

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            IDbContextTransaction? transaction = null;
            if (_dbContext.Database.IsRelational())
            {
                transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            }

            try
            {
                var order = await _dbContext.Orders
                    .Include(o => o.Items)
                        .ThenInclude(i => i.Modifiers)
                    .FirstOrDefaultAsync(
                        o => o.Id == orderId && o.OrganizationId == organizationId && o.BranchId == branchId,
                        cancellationToken);

                if (order is null)
                {
                    return BillingResult.Failure("Order not found in this branch.");
                }

                var existingBill = await _dbContext.Bills
                    .FirstOrDefaultAsync(b => b.OrderId == order.Id, cancellationToken);
                if (existingBill is not null)
                {
                    if (transaction is not null) await transaction.CommitAsync(cancellationToken);
                    return BillingResult.Success(existingBill.Id, existingBill.Sequence);
                }

                if (order.Status is OrderStatus.Cancelled or OrderStatus.Completed)
                {
                    return BillingResult.Failure("This order is closed and cannot be billed.");
                }

                if (!OrderWorkflow.CanSendToBilling(order))
                {
                    return BillingResult.Failure("Serve every active item before sending the order to billing.");
                }

                var organization = await _dbContext.RestaurantOrganizations
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.Id == organizationId, cancellationToken);
                var policy = await GetOrCreatePolicyAsync(organizationId, cancellationToken);
                var now = DateTime.UtcNow;
                var actorId = GetActorId(httpContext) ?? Guid.Empty;
                if (actorId == Guid.Empty)
                {
                    return BillingResult.Failure("Unable to resolve the current user.");
                }

                var lines = BuildLines(order);
                if (lines.Count == 0)
                {
                    return BillingResult.Failure("There are no chargeable items on this order.");
                }

                var subtotal = Math.Round(lines.Sum(l => l.LineTotal), 2);
                var discount = 0m;
                var grandTotal = subtotal;
                if (grandTotal < 0) grandTotal = 0;

                var bill = new Bill
                {
                    OrganizationId = organizationId,
                    BranchId = branchId,
                    OrderId = order.Id,
                    Status = BillStatus.Open,
                    Currency = string.IsNullOrWhiteSpace(organization?.Currency) ? "NPR" : organization.Currency,
                    Subtotal = subtotal,
                    DiscountAmount = discount,
                    TaxableAmount = grandTotal,
                    TaxRate = 0m,
                    TaxLabel = string.Empty,
                    TaxAmount = 0m,
                    ServiceCharge = 0m,
                    ServiceChargeLabel = string.Empty,
                    GrandTotal = grandTotal,
                    PanVatNumber = policy.PanVatNumber,
                    VatOffice = null,
                    ReceiptFooter = string.IsNullOrWhiteSpace(policy.ReceiptFooter) ? "Thank you for dining with us." : policy.ReceiptFooter,
                    CreatedAtUtc = now,
                    IssuedAtUtc = now,
                    CreatedByUserId = actorId
                };

                foreach (var line in lines)
                {
                    line.BillId = bill.Id;
                    bill.Lines.Add(line);
                }

                await AssignBillNumberAsync(bill, cancellationToken);

                order.Status = OrderStatus.AwaitingBilling;
                order.SentToBillingAtUtc = now;
                order.SentToBillingByUserId = actorId;
                order.UpdatedAtUtc = now;

                _dbContext.Bills.Add(bill);

                _auditLog.StageLog(
                    httpContext,
                    "billing.bill.created",
                    nameof(Bill),
                    bill.Id.ToString(),
                    organizationId: organizationId,
                    branchId: branchId,
                    detailsJson: AuditDetails.Serialize(new
                    {
                        bill.BillNumber,
                        order.OrderNumber,
                        bill.Subtotal,
                        bill.DiscountAmount,
                        bill.GrandTotal
                    }));

                await _dbContext.SaveChangesAsync(cancellationToken);
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return BillingResult.Success(bill.Id, bill.Sequence);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                _dbContext.ChangeTracker.Clear();
                var bill = await _dbContext.Bills.AsNoTracking()
                    .FirstOrDefaultAsync(b => b.OrderId == orderId && b.OrganizationId == organizationId, cancellationToken);
                if (bill is not null)
                {
                    return BillingResult.Success(bill.Id, bill.Sequence);
                }
                return BillingResult.Failure("Could not generate the bill. Please try again.");
            }
            finally
            {
                if (transaction is not null) await transaction.DisposeAsync();
            }
        });
    }

    public async Task<BillingResult> RecordPaymentAsync(
        Guid billId,
        Guid organizationId,
        Guid branchId,
        PaymentMethod method,
        decimal amount,
        decimal? cashReceived,
        string? reference,
        string? notes,
        string? idempotencyKey,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!(await _authorizationService.AuthorizeAsync(httpContext.User, Permissions.Payments.Manage)).Succeeded)
        {
            return BillingResult.Failure("You are not allowed to record payments.");
        }

        if (amount <= 0)
        {
            return BillingResult.Failure("Payment amount must be greater than zero.");
        }

        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (key is not null)
        {
            var existing = await _dbContext.Payments.AsNoTracking()
                .Where(p => p.BillId == billId && p.OrganizationId == organizationId && p.BranchId == branchId && p.IdempotencyKey == key)
                .Select(p => p.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing != Guid.Empty)
            {
                return BillingResult.Success(billId);
            }
        }

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            IDbContextTransaction? transaction = null;
            if (_dbContext.Database.IsRelational())
            {
                transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            }

            try
            {
                var bill = await _dbContext.Bills
                    .Include(b => b.Payments)
                    .Include(b => b.Refunds)
                    .Include(b => b.Order)
                    .FirstOrDefaultAsync(
                        b => b.Id == billId && b.OrganizationId == organizationId && b.BranchId == branchId,
                        cancellationToken);

                if (bill is null) return BillingResult.Failure("Bill not found.");
                if (bill.Status == BillStatus.Voided) return BillingResult.Failure("This bill is voided.");
                if (bill.Status == BillStatus.Paid) return BillingResult.Failure("This bill is already fully paid.");

                var paid = ConfirmedPaidAmount(bill);
                var due = Math.Round(bill.GrandTotal - paid, 2);
                if (due <= 0)
                {
                    return BillingResult.Failure("This bill is already fully paid.");
                }

                amount = Math.Round(amount, 2);
                if (amount > due)
                {
                    amount = due;
                }

                decimal? change = null;
                if (method == PaymentMethod.Cash)
                {
                    if (cashReceived is null || cashReceived < amount)
                    {
                        return BillingResult.Failure("Cash received must be at least the payment amount.");
                    }
                    change = Math.Round(cashReceived.Value - amount, 2);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(reference))
                    {
                        return BillingResult.Failure("Enter a QR/reference number for QR payments.");
                    }
                }

                var actorId = GetActorId(httpContext);
                if (actorId is null) return BillingResult.Failure("Unable to resolve the current user.");
                var now = DateTime.UtcNow;

                var payment = new Payment
                {
                    BillId = bill.Id,
                    OrganizationId = organizationId,
                    BranchId = branchId,
                    Method = method,
                    Status = PaymentStatus.Confirmed,
                    Amount = amount,
                    CashReceived = method == PaymentMethod.Cash ? Math.Round(cashReceived ?? 0, 2) : null,
                    ChangeReturned = change,
                    Provider = method == PaymentMethod.QR ? "QR" : "Cash",
                    ProviderDetail = method == PaymentMethod.QR ? "Manual QR" : null,
                    TransactionReference = TrimOrNull(reference),
                    IdempotencyKey = key,
                    Notes = TrimOrNull(notes),
                    ReceivedAtUtc = now,
                    ConfirmedAtUtc = now,
                    ReceivedByUserId = actorId.Value,
                    VerifiedByUserId = actorId.Value
                };

                _dbContext.Payments.Add(payment);
                bill.Payments.Add(payment);

                var newPaid = Math.Round(paid + payment.Amount, 2);
                if (newPaid >= bill.GrandTotal)
                {
                    bill.Status = BillStatus.Paid;
                    bill.SettledAtUtc = now;
                    bill.SettledByUserId = actorId.Value;
                    if (bill.Order is not null)
                    {
                        bill.Order.Status = OrderStatus.Completed;
                        bill.Order.CompletedAtUtc = now;
                        bill.Order.UpdatedAtUtc = now;
                        if (bill.Order.DiningTableId is Guid tableId)
                        {
                            await _tableStatusService.ReleaseIfIdleAsync(tableId, bill.OrderId, cancellationToken);
                        }
                    }
                }
                else
                {
                    bill.Status = BillStatus.PartiallyPaid;
                }
                bill.UpdatedAtUtc = now;

                _auditLog.StageLog(
                    httpContext,
                    "billing.payment.recorded",
                    nameof(Payment),
                    payment.Id.ToString(),
                    organizationId: organizationId,
                    branchId: branchId,
                    detailsJson: AuditDetails.Serialize(new
                    {
                        bill.BillNumber,
                        payment.Method,
                        payment.Amount,
                        payment.TransactionReference,
                        bill.Status
                    }));

                await _dbContext.SaveChangesAsync(cancellationToken);
                if (transaction is not null) await transaction.CommitAsync(cancellationToken);
                return BillingResult.Success(bill.Id, bill.Sequence);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                if (transaction is not null) await transaction.RollbackAsync(cancellationToken);
                _dbContext.ChangeTracker.Clear();
                return BillingResult.Success(billId);
            }
            finally
            {
                if (transaction is not null) await transaction.DisposeAsync();
            }
        });
    }

    public async Task<BillingResult> VoidBillAsync(
        Guid billId,
        Guid organizationId,
        Guid branchId,
        string reason,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!(await _authorizationService.AuthorizeAsync(httpContext.User, Permissions.Payments.Manage)).Succeeded)
        {
            return BillingResult.Failure("You are not allowed to void bills.");
        }

        reason = (reason ?? string.Empty).Trim();
        if (reason.Length < 3) return BillingResult.Failure("Provide a reason for voiding this bill.");

        var bill = await _dbContext.Bills
            .Include(b => b.Payments)
            .Include(b => b.Order)
            .FirstOrDefaultAsync(b => b.Id == billId && b.OrganizationId == organizationId && b.BranchId == branchId, cancellationToken);
        if (bill is null) return BillingResult.Failure("Bill not found.");
        if (bill.Status == BillStatus.Voided) return BillingResult.Success(bill.Id, bill.Sequence);
        if (bill.Payments.Any(p => p.Status == PaymentStatus.Confirmed))
        {
            return BillingResult.Failure("A bill with confirmed payments cannot be voided. Record a refund instead.");
        }

        var actorId = GetActorId(httpContext);
        if (actorId is null) return BillingResult.Failure("Unable to resolve the current user.");
        var now = DateTime.UtcNow;
        bill.Status = BillStatus.Voided;
        bill.VoidedAtUtc = now;
        bill.VoidedByUserId = actorId.Value;
        bill.VoidReason = reason.Length > 500 ? reason[..500] : reason;
        bill.UpdatedAtUtc = now;
        if (bill.Order is not null && bill.Order.Status == OrderStatus.AwaitingBilling)
        {
            bill.Order.Status = OrderStatus.Served;
            bill.Order.SentToBillingAtUtc = null;
            bill.Order.SentToBillingByUserId = null;
            bill.Order.UpdatedAtUtc = now;
        }

        _auditLog.StageLog(httpContext, "billing.bill.voided", nameof(Bill), bill.Id.ToString(),
            organizationId: organizationId, branchId: branchId,
            detailsJson: AuditDetails.Serialize(new { bill.BillNumber, reason = bill.VoidReason }));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return BillingResult.Success(bill.Id, bill.Sequence);
    }

    public async Task<BillingResult> ApplyDiscountAsync(
        Guid billId,
        Guid organizationId,
        Guid branchId,
        decimal discountAmount,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!(await _authorizationService.AuthorizeAsync(httpContext.User, Permissions.Payments.Manage)).Succeeded)
        {
            return BillingResult.Failure("You are not allowed to edit bills.");
        }

        var bill = await _dbContext.Bills
            .Include(b => b.Payments)
            .FirstOrDefaultAsync(b => b.Id == billId && b.OrganizationId == organizationId && b.BranchId == branchId, cancellationToken);
        if (bill is null) return BillingResult.Failure("Bill not found.");
        if (bill.Status is BillStatus.Paid or BillStatus.Voided) return BillingResult.Failure("This bill can no longer be edited.");
        if (bill.Payments.Any(p => p.Status == PaymentStatus.Confirmed)) return BillingResult.Failure("Discount cannot be changed after a payment is recorded.");

        discountAmount = Math.Round(discountAmount, 2);
        if (discountAmount < 0 || discountAmount > bill.Subtotal)
        {
            return BillingResult.Failure("Discount must be between 0 and the subtotal.");
        }

        bill.DiscountAmount = discountAmount;
        bill.ServiceCharge = 0m;
        bill.TaxAmount = 0m;
        bill.TaxRate = 0m;
        bill.GrandTotal = Math.Round(bill.Subtotal - bill.DiscountAmount, 2);
        if (bill.GrandTotal < 0) bill.GrandTotal = 0;
        bill.TaxableAmount = bill.GrandTotal;
        bill.UpdatedAtUtc = DateTime.UtcNow;

        _auditLog.StageLog(httpContext, "billing.bill.discount-updated", nameof(Bill), bill.Id.ToString(),
            organizationId: organizationId, branchId: branchId,
            detailsJson: AuditDetails.Serialize(new { bill.BillNumber, bill.DiscountAmount, bill.GrandTotal }));
        await _dbContext.SaveChangesAsync(cancellationToken);
        return BillingResult.Success(bill.Id, bill.Sequence);
    }

    public async Task<BillingPolicy> GetOrCreatePolicyAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        var policy = await _dbContext.BillingPolicies
            .FirstOrDefaultAsync(p => p.OrganizationId == organizationId, cancellationToken);
        if (policy is not null) return policy;

        policy = new BillingPolicy
        {
            OrganizationId = organizationId,
            TaxRate = 0m,
            ServiceChargeRate = 0m,
            TaxLabel = string.Empty,
            ServiceChargeLabel = string.Empty,
            ReceiptFooter = "Thank you for dining with us.",
            IsActive = true
        };
        _dbContext.BillingPolicies.Add(policy);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return policy;
    }

    public static decimal ConfirmedPaidAmount(Bill bill)
    {
        var paid = bill.Payments.Where(p => p.Status == PaymentStatus.Confirmed).Sum(p => p.Amount);
        var refunded = bill.Refunds.Where(r => r.Status == RefundStatus.Completed).Sum(r => r.Amount);
        return Math.Round(paid - refunded, 2);
    }

    public static decimal DueAmount(Bill bill)
    {
        var due = Math.Round(bill.GrandTotal - ConfirmedPaidAmount(bill), 2);
        return due < 0 ? 0 : due;
    }

    private static List<BillLine> BuildLines(Order order)
    {
        return order.Items
            .Where(i => i.Status != OrderItemStatus.Cancelled)
            .Select(i => new BillLine
            {
                OrderItemId = i.Id,
                Name = i.Name,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                ModifierTotal = i.ModifierTotal,
                ModifierDetails = i.Modifiers.Count == 0
                    ? null
                    : string.Join(", ", i.Modifiers.Select(m => $"{m.GroupName}: {m.OptionName}")),
                Notes = i.Notes,
                LineTotal = Math.Round((i.UnitPrice + i.ModifierTotal) * i.Quantity, 2)
            })
            .ToList();
    }

    private async Task AssignBillNumberAsync(Bill bill, CancellationToken cancellationToken)
    {
        var branch = await _dbContext.Branches.AsNoTracking()
            .Where(b => b.Id == bill.BranchId)
            .Select(b => new { b.Code })
            .FirstOrDefaultAsync(cancellationToken);
        var prefix = SanitizeCode(branch?.Code);

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var max = await _dbContext.Bills
                .Where(b => b.OrganizationId == bill.OrganizationId && b.BranchId == bill.BranchId)
                .MaxAsync(b => (int?)b.Sequence, cancellationToken) ?? 0;
            bill.Sequence = max + 1;
            bill.BillNumber = $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{bill.Sequence:00000}";
            var exists = await _dbContext.Bills.AnyAsync(
                b => b.OrganizationId == bill.OrganizationId && b.BranchId == bill.BranchId &&
                     (b.Sequence == bill.Sequence || b.BillNumber == bill.BillNumber),
                cancellationToken);
            if (!exists) return;
        }

        bill.Sequence = (int)(DateTime.UtcNow.Ticks % 1_000_000);
        bill.BillNumber = $"{prefix}-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }

    private static string SanitizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "BILL";
        var chars = code.Trim().ToUpperInvariant().Where(ch => char.IsLetterOrDigit(ch) || ch == '-').ToArray();
        return chars.Length == 0 ? "BILL" : new string(chars);
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
        => ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation;

    private static Guid? GetActorId(HttpContext httpContext)
    {
        var value = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
