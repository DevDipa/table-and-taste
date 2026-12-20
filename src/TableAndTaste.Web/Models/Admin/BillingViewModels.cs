using System.ComponentModel.DataAnnotations;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Admin;

public class BillingIndexViewModel
{
    public string BranchName { get; set; } = string.Empty;
    public bool CanManage { get; set; }
    public bool CanManagePolicy { get; set; }
    public List<BillRowViewModel> Bills { get; set; } = new();
    public int OpenCount { get; set; }
    public int PaidTodayCount { get; set; }
    public decimal PaidTodayTotal { get; set; }
    public string Currency { get; set; } = "Rs.";
}

public class BillRowViewModel
{
    public Guid Id { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public int OrderNumber { get; set; }
    public string TableLabel { get; set; } = "-";
    public BillStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public decimal GrandTotal { get; set; }
    public decimal DueAmount { get; set; }
    public string CreatedLocal { get; set; } = string.Empty;
}

public class BillDetailsViewModel
{
    public Guid Id { get; set; }
    public string BillNumber { get; set; } = string.Empty;
    public int OrderNumber { get; set; }
    public Guid OrderId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string OrganizationName { get; set; } = string.Empty;
    public string? TableLabel { get; set; }
    public string? GuestName { get; set; }
    public BillStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public string Currency { get; set; } = "Rs.";
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal DueAmount { get; set; }
    public decimal ChangeReturned { get; set; }
    public string ReceiptFooter { get; set; } = string.Empty;
    public string CreatedLocal { get; set; } = string.Empty;
    public string? SettledLocal { get; set; }
    public string? VoidReason { get; set; }
    public bool CanManage { get; set; }
    public List<BillLineViewModel> Lines { get; set; } = new();
    public List<PaymentRowViewModel> Payments { get; set; } = new();
    public RecordPaymentInput Payment { get; set; } = new();
    public DiscountInput Discount { get; set; } = new();
}

public class BillLineViewModel
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal ModifierTotal { get; set; }
    public decimal LineTotal { get; set; }
    public string? ModifierDetails { get; set; }
    public string? Notes { get; set; }
}

public class PaymentRowViewModel
{
    public DateTime ReceivedAtUtc { get; set; }
    public string ReceivedLocal { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public decimal? CashReceived { get; set; }
    public decimal? ChangeReturned { get; set; }
}

public class RecordPaymentInput
{
    public Guid BillId { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;

    [Range(0.01, 99999999)]
    public decimal Amount { get; set; }

    [Range(0, 99999999)]
    public decimal? CashReceived { get; set; }

    [StringLength(128)]
    public string? Reference { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
}

public class DiscountInput
{
    public Guid BillId { get; set; }

    [Range(0, 99999999)]
    public decimal DiscountAmount { get; set; }
}

public class VoidBillInput
{
    public Guid BillId { get; set; }

    [Required]
    [StringLength(500, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}

public class BillingPolicyViewModel
{
    [Required]
    [StringLength(300)]
    [Display(Name = "Receipt footer")]
    public string ReceiptFooter { get; set; } = "Thank you for dining with us.";
}
