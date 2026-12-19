using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Tests.Services;

public sealed class TableStatusRulesTests
{
    [Theory]
    [InlineData(DiningTableStatus.Available, DiningTableStatus.Occupied)]
    [InlineData(DiningTableStatus.Reserved, DiningTableStatus.Occupied)]
    [InlineData(DiningTableStatus.Occupied, DiningTableStatus.Occupied)]
    public void ForNewOrder_MarksDineInTableOccupied(
        DiningTableStatus current,
        DiningTableStatus expected)
    {
        Assert.Equal(expected, TableStatusRules.ForNewOrder(current));
    }

    [Fact]
    public void ForNewOrder_RejectsInactiveTable()
    {
        Assert.Null(TableStatusRules.ForNewOrder(DiningTableStatus.Inactive));
    }

    [Theory]
    [InlineData(DiningTableStatus.Available)]
    [InlineData(DiningTableStatus.Reserved)]
    [InlineData(DiningTableStatus.Inactive)]
    public void ForRelease_LeavesNonOccupiedTablesAlone(DiningTableStatus current)
    {
        Assert.Null(TableStatusRules.ForRelease(current, false));
    }

    [Fact]
    public void ForRelease_WaitsForOtherActiveOrders()
    {
        Assert.Null(TableStatusRules.ForRelease(DiningTableStatus.Occupied, true));
    }

    [Fact]
    public void ForRelease_MakesIdleOccupiedTableAvailable()
    {
        Assert.Equal(
            DiningTableStatus.Available,
            TableStatusRules.ForRelease(DiningTableStatus.Occupied, false));
    }

    [Fact]
    public void ForManualChange_KeepsOccupiedWhenOrderIsActive()
    {
        Assert.Equal(
            DiningTableStatus.Occupied,
            TableStatusRules.ForManualChange(DiningTableStatus.Occupied, true));
    }

    [Theory]
    [InlineData(DiningTableStatus.Available)]
    [InlineData(DiningTableStatus.Reserved)]
    [InlineData(DiningTableStatus.Inactive)]
    public void ForManualChange_RejectsConflictingStatusWhileOrderIsActive(
        DiningTableStatus requested)
    {
        Assert.Null(TableStatusRules.ForManualChange(requested, true));
    }

    [Theory]
    [InlineData(DiningTableStatus.Available)]
    [InlineData(DiningTableStatus.Reserved)]
    [InlineData(DiningTableStatus.Inactive)]
    public void ForManualChange_AllowsChangesWhenNoOrderIsActive(DiningTableStatus requested)
    {
        Assert.Equal(requested, TableStatusRules.ForManualChange(requested, false));
    }
}
