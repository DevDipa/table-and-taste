using Microsoft.EntityFrameworkCore;
using TableAndTaste.Web.Data;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public enum TableStatusOutcome
{
    Changed,
    Unchanged,
    Rejected,
    NotFound
}

public sealed record TableStatusResult
{
    public TableStatusOutcome Outcome { get; init; }
    public DiningTable? Table { get; init; }
    public string? Error { get; init; }
    public bool Changed => Outcome == TableStatusOutcome.Changed;

    public static TableStatusResult Success(DiningTable table, bool changed)
        => new()
        {
            Outcome = changed ? TableStatusOutcome.Changed : TableStatusOutcome.Unchanged,
            Table = table
        };

    public static TableStatusResult Reject(DiningTable table, string error)
        => new() { Outcome = TableStatusOutcome.Rejected, Table = table, Error = error };

    public static TableStatusResult Missing()
        => new() { Outcome = TableStatusOutcome.NotFound };
}

public sealed class TableStatusService
{
    private readonly ApplicationDbContext _dbContext;

    public TableStatusService(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TableStatusResult> MarkOccupiedAsync(
        Guid tableId,
        Guid branchId,
        CancellationToken cancellationToken)
    {
        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.Id == tableId && candidate.BranchId == branchId,
            cancellationToken);

        if (table is null)
        {
            return TableStatusResult.Missing();
        }

        var next = TableStatusRules.ForNewOrder(table.Status);
        if (next is null)
        {
            return TableStatusResult.Reject(table, "This table is inactive.");
        }

        return Apply(table, next.Value);
    }

    public async Task<TableStatusResult> ReleaseIfIdleAsync(
        Guid tableId,
        Guid? excludedOrderId,
        CancellationToken cancellationToken)
    {
        var hasOtherActiveOrder = await _dbContext.Orders.AnyAsync(
            candidate => candidate.DiningTableId == tableId &&
                         candidate.Id != excludedOrderId &&
                         candidate.Status != OrderStatus.Completed &&
                         candidate.Status != OrderStatus.Cancelled,
            cancellationToken);

        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.Id == tableId,
            cancellationToken);

        if (table is null)
        {
            return TableStatusResult.Missing();
        }

        var next = TableStatusRules.ForRelease(table.Status, hasOtherActiveOrder);
        return next is null ? TableStatusResult.Success(table, false) : Apply(table, next.Value);
    }

    public async Task<TableStatusResult> SetStatusAsync(
        Guid tableId,
        Guid branchId,
        DiningTableStatus requested,
        CancellationToken cancellationToken)
    {
        var table = await _dbContext.DiningTables.FirstOrDefaultAsync(
            candidate => candidate.Id == tableId && candidate.BranchId == branchId,
            cancellationToken);

        if (table is null)
        {
            return TableStatusResult.Missing();
        }

        var hasActiveOrder = await _dbContext.Orders.AnyAsync(
            candidate => candidate.DiningTableId == tableId &&
                         candidate.Status != OrderStatus.Completed &&
                         candidate.Status != OrderStatus.Cancelled,
            cancellationToken);

        var allowed = TableStatusRules.ForManualChange(requested, hasActiveOrder);
        if (allowed is null)
        {
            return TableStatusResult.Reject(
                table,
                "This table has an active order. Complete or cancel the order before changing its status.");
        }

        return Apply(table, allowed.Value);
    }

    private static TableStatusResult Apply(DiningTable table, DiningTableStatus status)
    {
        if (table.Status == status)
        {
            return TableStatusResult.Success(table, false);
        }

        table.Status = status;
        return TableStatusResult.Success(table, true);
    }
}

