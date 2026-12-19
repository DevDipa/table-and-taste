namespace TableAndTaste.Web.Models.Domain;

public enum BillStatus
{
    Open,
    PartiallyPaid,
    Paid,
    Voided
}

public enum PaymentMethod
{
    Cash,
    QR
}

public enum PaymentStatus
{
    Pending,
    Confirmed,
    Failed,
    Voided,
    Refunded
}

public enum RefundStatus
{
    Pending,
    Completed,
    Failed,
    Voided
}

public enum RefundMethod
{
    OriginalPayment,
    Cash,
    QR
}
