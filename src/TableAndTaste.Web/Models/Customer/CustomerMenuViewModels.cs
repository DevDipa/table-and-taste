namespace TableAndTaste.Web.Models.Customer;

public class CustomerMenuViewModel
{
    public string Token { get; set; } = string.Empty;
    public string BrandName { get; set; } = "Table & Taste";
    public string BranchName { get; set; } = string.Empty;
    public string TableLabel { get; set; } = string.Empty;
    public string Zone { get; set; } = string.Empty;
    public string Currency { get; set; } = "Rs.";
    public List<CustomerMenuCategoryViewModel> Categories { get; set; } = new();
    public Guid? OpenOrderId { get; set; }
    public int? OpenOrderNumber { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
}

public class CustomerMenuCategoryViewModel
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<CustomerMenuItemViewModel> Items { get; set; } = new();
}

public class CustomerMenuItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string? ImagePath { get; set; }
    public bool IsVegetarian { get; set; }
    public List<CustomerModifierGroupViewModel> ModifierGroups { get; set; } = new();
}

public class CustomerModifierGroupViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MinSelect { get; set; }
    public int MaxSelect { get; set; }
    public bool IsRequired { get; set; }
    public List<CustomerModifierOptionViewModel> Options { get; set; } = new();
}

public class CustomerModifierOptionViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal PriceDelta { get; set; }
    public bool IsDefault { get; set; }
}

public class PlaceOrderRequest
{
    public string Token { get; set; } = string.Empty;
    public string? GuestName { get; set; }
    public string? Notes { get; set; }
    public List<PlaceOrderItemRequest> Items { get; set; } = new();
}

public class PlaceOrderItemRequest
{
    public Guid MenuItemId { get; set; }
    public int Quantity { get; set; }
    public string? Notes { get; set; }
    public List<Guid> SelectedOptionIds { get; set; } = new();
}

public class ServiceRequestInput
{
    public string Token { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class CustomerOrderStatusViewModel
{
    public string Token { get; set; } = string.Empty;
    public string BrandName { get; set; } = "Table & Taste";
    public string BranchName { get; set; } = string.Empty;
    public string TableLabel { get; set; } = string.Empty;
    public string Zone { get; set; } = string.Empty;
    public string Currency { get; set; } = "Rs.";
    public bool HasOrder { get; set; }
    public Guid? OrderId { get; set; }
    public int? OrderNumber { get; set; }
    public string? GuestName { get; set; }
    public string? StatusLabel { get; set; }
    public string StatusKey { get; set; } = "open";
    public bool SentToKitchen { get; set; }
    public string? PlacedLocal { get; set; }
    public string? SentToKitchenLocal { get; set; }
    public List<CustomerOrderItemViewModel> Items { get; set; } = new();
    public List<CustomerServiceRequestViewModel> ServiceRequests { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal Total { get; set; }
    public string? Message { get; set; }
    public string? Error { get; set; }
}

public class CustomerOrderItemViewModel
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusKey { get; set; } = "pending";
    public List<string> Modifiers { get; set; } = new();
    public string? Notes { get; set; }
}

public class CustomerServiceRequestViewModel
{
    public string TypeLabel { get; set; } = string.Empty;
    public string StatusLabel { get; set; } = string.Empty;
    public string StatusKey { get; set; } = "open";
    public string CreatedLocal { get; set; } = string.Empty;
}

