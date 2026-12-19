using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Services;

public static class OrderWorkflow
{
    public static bool CanEditItems(Order order)
    {
        return order.Status is not (OrderStatus.AwaitingBilling or OrderStatus.Completed or OrderStatus.Cancelled);
    }

    public static bool CanSendToBilling(Order order)
    {
        if (!CanEditItems(order) || order.SentToBillingAtUtc is not null)
        {
            return false;
        }

        var activeItems = order.Items
            .Where(item => item.Status != OrderItemStatus.Cancelled)
            .ToList();

        return activeItems.Count > 0 &&
               order.SentToKitchenAtUtc is not null &&
               activeItems.All(item => item.Status == OrderItemStatus.Served);
    }

    public static decimal CalculateLineTotal(OrderItem item)
    {
        return Math.Round((item.UnitPrice + item.ModifierTotal) * item.Quantity, 2);
    }

    public static void RecalculateTotals(Order order)
    {
        foreach (var item in order.Items.Where(item => item.Status != OrderItemStatus.Cancelled))
        {
            item.LineTotal = CalculateLineTotal(item);
        }

        order.Subtotal = Math.Round(
            order.Items
                .Where(item => item.Status != OrderItemStatus.Cancelled)
                .Sum(item => item.LineTotal),
            2);
        order.TotalAmount = Math.Round(order.Subtotal + order.TaxAmount, 2);
        order.UpdatedAtUtc = DateTime.UtcNow;
    }

    public static void RefreshStatus(Order order)
    {
        if (order.Status is OrderStatus.AwaitingBilling or OrderStatus.Completed or OrderStatus.Cancelled)
        {
            return;
        }

        var activeItems = order.Items
            .Where(item => item.Status != OrderItemStatus.Cancelled)
            .ToList();

        if (activeItems.Count == 0 || order.SentToKitchenAtUtc is null)
        {
            order.Status = OrderStatus.Open;
            return;
        }

        if (activeItems.Any(item => item.Status == OrderItemStatus.Preparing))
        {
            order.Status = OrderStatus.InProgress;
            return;
        }

        if (activeItems.Any(item => item.Status == OrderItemStatus.Pending))
        {
            order.Status = OrderStatus.SentToKitchen;
            return;
        }

        if (activeItems.Any(item => item.Status == OrderItemStatus.Ready))
        {
            order.Status = OrderStatus.Ready;
            return;
        }

        if (activeItems.All(item => item.Status == OrderItemStatus.Served))
        {
            order.Status = OrderStatus.Served;
            return;
        }

        order.Status = OrderStatus.SentToKitchen;
    }

    public static string StatusLabel(OrderStatus status)
    {
        return status switch
        {
            OrderStatus.Open => "Open",
            OrderStatus.SentToKitchen => "Sent to kitchen",
            OrderStatus.InProgress => "Preparing",
            OrderStatus.Ready => "Ready to serve",
            OrderStatus.Served => "Served",
            OrderStatus.AwaitingBilling => "Awaiting billing",
            OrderStatus.Completed => "Completed",
            OrderStatus.Cancelled => "Cancelled",
            _ => status.ToString()
        };
    }

    public static string StatusTone(OrderStatus status)
    {
        return status switch
        {
            OrderStatus.Open => "bg-secondary-lt",
            OrderStatus.SentToKitchen => "bg-blue-lt",
            OrderStatus.InProgress => "bg-orange-lt",
            OrderStatus.Ready => "bg-yellow-lt",
            OrderStatus.Served => "bg-teal-lt",
            OrderStatus.AwaitingBilling => "bg-purple-lt",
            OrderStatus.Completed => "bg-success-lt",
            OrderStatus.Cancelled => "bg-danger-lt",
            _ => "bg-secondary-lt"
        };
    }

    public static string ItemStatusLabel(OrderItemStatus status)
    {
        return status switch
        {
            OrderItemStatus.Pending => "New",
            OrderItemStatus.Preparing => "Preparing",
            OrderItemStatus.Ready => "Ready",
            OrderItemStatus.Served => "Served",
            OrderItemStatus.Cancelled => "Cancelled",
            _ => status.ToString()
        };
    }

    public static string ItemStatusTone(OrderItemStatus status)
    {
        return status switch
        {
            OrderItemStatus.Pending => "bg-blue-lt",
            OrderItemStatus.Preparing => "bg-orange-lt",
            OrderItemStatus.Ready => "bg-yellow-lt",
            OrderItemStatus.Served => "bg-success-lt",
            OrderItemStatus.Cancelled => "bg-danger-lt",
            _ => "bg-secondary-lt"
        };
    }

    public static string ServiceTypeLabel(ServiceRequestType type)
    {
        return type switch
        {
            ServiceRequestType.CallWaiter => "Call waiter",
            ServiceRequestType.RequestBill => "Request bill",
            ServiceRequestType.Water => "Water",
            ServiceRequestType.Assistance => "Assistance",
            _ => type.ToString()
        };
    }

    public static string ServiceStatusLabel(ServiceRequestStatus status)
    {
        return status switch
        {
            ServiceRequestStatus.Open => "Open",
            ServiceRequestStatus.Acknowledged => "Acknowledged",
            ServiceRequestStatus.Resolved => "Resolved",
            ServiceRequestStatus.Cancelled => "Cancelled",
            _ => status.ToString()
        };
    }

    public static string ServiceStatusTone(ServiceRequestStatus status)
    {
        return status switch
        {
            ServiceRequestStatus.Open => "bg-orange-lt",
            ServiceRequestStatus.Acknowledged => "bg-blue-lt",
            ServiceRequestStatus.Resolved => "bg-success-lt",
            ServiceRequestStatus.Cancelled => "bg-secondary-lt",
            _ => "bg-secondary-lt"
        };
    }
}

