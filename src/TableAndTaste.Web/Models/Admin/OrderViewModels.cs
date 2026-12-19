using System.ComponentModel.DataAnnotations;
using TableAndTaste.Web.Models.Domain;

namespace TableAndTaste.Web.Models.Admin;

public class OrderIndexViewModel
{
    public List<OrderRowViewModel> ActiveOrders { get; set; } = new();
    public List<OrderRowViewModel> RecentOrders { get; set; } = new();
    public bool CanCreate { get; set; }
    public bool CanViewKitchen { get; set; }
    public bool CanViewServiceRequests { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int TodayCount { get; set; }
    public int OpenCount { get; set; }
    public int KitchenQueueCount { get; set; }
}

public class OrderRowViewModel
{
    public Guid Id { get; set; }
    public int OrderNumber { get; set; }
    public OrderType Type { get; set; }
    public OrderStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public string TypeLabel { get; set; } = string.Empty;
    public string? TableLabel { get; set; }
    public string? GuestName { get; set; }
    public int ItemCount { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedLocal { get; set; } = string.Empty;
    public string CreatedRelative { get; set; } = string.Empty;
}

public class OrderCreateViewModel
{
    [Required]
    public OrderType Type { get; set; } = OrderType.DineIn;

    public Guid? DiningTableId { get; set; }

    [StringLength(200)]
    [Display(Name = "Guest name")]
    public string? GuestName { get; set; }

    [StringLength(40)]
    [Phone]
    [Display(Name = "Guest phone")]
    public string? GuestPhone { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public List<TableOptionViewModel> Tables { get; set; } = new();
}

public sealed record TableOptionViewModel(
    Guid Id,
    string Label,
    string Zone,
    int Seats,
    DiningTableStatus Status,
    bool HasActiveOrder);

public class OrderDetailsViewModel
{
    public Guid Id { get; set; }
    public int OrderNumber { get; set; }
    public OrderType Type { get; set; }
    public string TypeLabel { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public string? TableLabel { get; set; }
    public string? Zone { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }
    public string? Notes { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string CreatedLocal { get; set; } = string.Empty;
    public DateTime? SentToKitchenAtUtc { get; set; }
    public string? SentToKitchenLocal { get; set; }
    public DateTime? SentToBillingAtUtc { get; set; }
    public string? SentToBillingLocal { get; set; }
    public string? SentToBillingByName { get; set; }
    public List<OrderItemViewModel> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "Rs.";
    public bool CanEditItems { get; set; }
    public bool CanSendToKitchen { get; set; }
    public bool CanMarkServed { get; set; }
    public bool CanSendToBilling { get; set; }
    public bool CanCancel { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public List<MenuCategoryPickerViewModel> Menu { get; set; } = new();
}

public class OrderItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal ModifierTotal { get; set; }
    public decimal LineTotal { get; set; }
    public OrderItemStatus Status { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusTone { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public List<string> Modifiers { get; set; } = new();
    public bool CanChangeQuantity { get; set; }
}

public class MenuCategoryPickerViewModel
{
    public string Name { get; set; } = string.Empty;
    public List<MenuItemPickerViewModel> Items { get; set; } = new();
}

public sealed record MenuItemPickerViewModel(
    Guid Id,
    string Name,
    decimal Price,
    string? ImagePath,
    bool HasModifiers);

public class AddOrderItemViewModel
{
    public Guid OrderId { get; set; }
    public int OrderNumber { get; set; }
    public Guid MenuItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }

    [Range(1, 50, ErrorMessage = "Quantity must be between 1 and 50.")]
    public int Quantity { get; set; } = 1;

    [StringLength(500)]
    [Display(Name = "Kitchen note")]
    public string? Notes { get; set; }

    public List<ModifierGroupViewModel> Groups { get; set; } = new();
    public List<Guid> SelectedOptionIds { get; set; } = new();
    public string Currency { get; set; } = "Rs.";
    public string? TableLabel { get; set; }
}

public class ModifierGroupViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MinSelect { get; set; }
    public int MaxSelect { get; set; }
    public bool IsRequired { get; set; }
    public List<ModifierOptionViewModel> Options { get; set; } = new();
}

public sealed record ModifierOptionViewModel(
    Guid Id,
    string Name,
    decimal PriceDelta,
    bool IsDefault,
    bool IsActive);

