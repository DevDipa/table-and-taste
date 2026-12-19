using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TableAndTaste.Web.Authorization;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public sealed record BillingTransferResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public int? OrderNumber { get; init; }

    public static BillingTransferResult Success(int orderNumber)
        => new() { Succeeded = true, OrderNumber = orderNumber };

    public static BillingTransferResult Failure(string error)
        => new() { Succeeded = false, Error = error };
}

public sealed class BillingTransferService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly AuditLogService _auditLog;
    private readonly IAuthorizationService _authorizationService;

    public BillingTransferService(
        ApplicationDbContext dbContext,
        AuditLogService auditLog,
        IAuthorizationService authorizationService)
    {
        _dbContext = dbContext;
        _auditLog = auditLog;
        _authorizationService = authorizationService;
    }

    public async Task<BillingTransferResult> TransferAsync(
        Guid orderId,
        Guid organizationId,
        Guid branchId,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!(await _authorizationService.AuthorizeAsync(
                httpContext.User,
                Permissions.Orders.Update)).Succeeded)
        {
            return BillingTransferResult.Failure("You are not allowed to send orders to billing.");
        }

        IDbContextTransaction? transaction = null;
        if (_dbContext.Database.IsRelational())
        {
            transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        }

        try
        {
            var order = await _dbContext.Orders
                .Include(candidate => candidate.Items)
                .FirstOrDefaultAsync(
                    candidate => candidate.Id == orderId &&
                                 candidate.OrganizationId == organizationId &&
                                 candidate.BranchId == branchId,
                    cancellationToken);

            if (order is null)
            {
                return BillingTransferResult.Failure("Order not found in this branch.");
            }

            if (order.Status is OrderStatus.Cancelled or OrderStatus.Completed or OrderStatus.AwaitingBilling ||
                order.SentToBillingAtUtc is not null)
            {
                return BillingTransferResult.Failure("This order has already been closed or sent to billing.");
            }

            if (await _dbContext.Bills.AnyAsync(bill => bill.OrderId == order.Id, cancellationToken))
            {
                return BillingTransferResult.Failure("A bill has already been generated for this order.");
            }

            if (!OrderWorkflow.CanSendToBilling(order))
            {
                return BillingTransferResult.Failure("Serve every active item before sending the order to billing.");
            }

            var now = DateTime.UtcNow;
            order.Status = OrderStatus.AwaitingBilling;
            order.SentToBillingAtUtc = now;
            order.SentToBillingByUserId = GetActorId(httpContext);
            order.UpdatedAtUtc = now;

            _auditLog.StageLog(
                httpContext,
                "orders.order.sent-to-billing",
                nameof(Order),
                order.Id.ToString(),
                organizationId: organizationId,
                branchId: branchId,
                detailsJson: AuditDetails.Serialize(new
                {
                    order.OrderNumber,
                    sentToBillingAtUtc = now,
                    itemCount = order.Items.Count(item => item.Status != OrderItemStatus.Cancelled)
                }));

            await _dbContext.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return BillingTransferResult.Success(order.OrderNumber);
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private static Guid? GetActorId(HttpContext httpContext)
    {
        var value = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
