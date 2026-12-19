using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public static class TableStatusRules
{
    public static DiningTableStatus? ForNewOrder(DiningTableStatus current)
        => current == DiningTableStatus.Inactive ? null : DiningTableStatus.Occupied;

    public static DiningTableStatus? ForRelease(DiningTableStatus current, bool hasOtherActiveOrder)
        => current == DiningTableStatus.Occupied && !hasOtherActiveOrder
            ? DiningTableStatus.Available
            : null;

    public static DiningTableStatus? ForManualChange(DiningTableStatus requested, bool hasActiveOrder)
        => hasActiveOrder && requested != DiningTableStatus.Occupied ? null : requested;
}

