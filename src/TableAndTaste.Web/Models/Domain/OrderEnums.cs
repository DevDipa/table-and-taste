namespace TableAndTaste.Web.Models.Domain;

public enum OrderType
{
    DineIn,
    Takeaway
}

public enum OrderStatus
{
    Open,
    SentToKitchen,
    InProgress,
    Ready,
    Served,
    AwaitingBilling,
    Completed,
    Cancelled
}

public enum OrderItemStatus
{
    Pending,
    Preparing,
    Ready,
    Served,
    Cancelled
}

public enum ServiceRequestType
{
    CallWaiter,
    RequestBill,
    Water,
    Assistance
}

public enum ServiceRequestStatus
{
    Open,
    Acknowledged,
    Resolved,
    Cancelled
}

