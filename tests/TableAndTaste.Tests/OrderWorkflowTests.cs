using TableAndTaste.Web.Models.Domain;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Tests;

public class OrderWorkflowTests
{
    private static Order NewOrder(params OrderItemStatus[] itemStatuses)
    {
        var order = new Order
        {
            Status = OrderStatus.Open,
            SentToKitchenAtUtc = DateTime.UtcNow
        };

        foreach (var status in itemStatuses)
        {
            order.Items.Add(new OrderItem
            {
                UnitPrice = 100m,
                Quantity = 1,
                Status = status
            });
        }

        return order;
    }

    [Fact]
    public void CalculateLineTotal_IncludesModifiersAndQuantity()
    {
        var item = new OrderItem { UnitPrice = 250m, ModifierTotal = 30m, Quantity = 2 };

        Assert.Equal(560m, OrderWorkflow.CalculateLineTotal(item));
    }

    [Fact]
    public void RecalculateTotals_IgnoresCancelledItems()
    {
        var order = new Order { TaxAmount = 10m };
        order.Items.Add(new OrderItem { UnitPrice = 100m, Quantity = 2, Status = OrderItemStatus.Pending });
        order.Items.Add(new OrderItem { UnitPrice = 50m, Quantity = 1, Status = OrderItemStatus.Served });
        order.Items.Add(new OrderItem { UnitPrice = 999m, Quantity = 1, Status = OrderItemStatus.Cancelled });

        OrderWorkflow.RecalculateTotals(order);

        Assert.Equal(250m, order.Subtotal);
        Assert.Equal(260m, order.TotalAmount);
        Assert.Equal(200m, order.Items.First().LineTotal);
    }

    [Fact]
    public void RefreshStatus_StaysOpenUntilSentToKitchen()
    {
        var order = NewOrder(OrderItemStatus.Pending);
        order.SentToKitchenAtUtc = null;

        OrderWorkflow.RefreshStatus(order);

        Assert.Equal(OrderStatus.Open, order.Status);
    }

    [Fact]
    public void RefreshStatus_SentWhenItemsPending()
    {
        var order = NewOrder(OrderItemStatus.Pending, OrderItemStatus.Served);

        OrderWorkflow.RefreshStatus(order);

        Assert.Equal(OrderStatus.SentToKitchen, order.Status);
    }

    [Fact]
    public void RefreshStatus_InProgressWhileAnyItemPreparing()
    {
        var order = NewOrder(OrderItemStatus.Pending, OrderItemStatus.Preparing, OrderItemStatus.Ready);

        OrderWorkflow.RefreshStatus(order);

        Assert.Equal(OrderStatus.InProgress, order.Status);
    }

    [Fact]
    public void RefreshStatus_ReadyWhenItemsReadyAndNothingPending()
    {
        var order = NewOrder(OrderItemStatus.Ready, OrderItemStatus.Served);

        OrderWorkflow.RefreshStatus(order);

        Assert.Equal(OrderStatus.Ready, order.Status);
    }

    [Fact]
    public void RefreshStatus_ServedWhenAllItemsServed()
    {
        var order = NewOrder(OrderItemStatus.Served, OrderItemStatus.Served);

        OrderWorkflow.RefreshStatus(order);

        Assert.Equal(OrderStatus.Served, order.Status);
    }

    [Fact]
    public void RefreshStatus_DoesNotReopenClosedOrders()
    {
        var order = NewOrder(OrderItemStatus.Pending);
        order.Status = OrderStatus.Completed;

        OrderWorkflow.RefreshStatus(order);

        Assert.Equal(OrderStatus.Completed, order.Status);
    }

    [Theory]
    [InlineData(ServiceRequestType.CallWaiter, "Call waiter")]
    [InlineData(ServiceRequestType.RequestBill, "Request bill")]
    [InlineData(ServiceRequestType.Water, "Water")]
    [InlineData(ServiceRequestType.Assistance, "Assistance")]
    public void ServiceTypeLabel_MapsAllTypes(ServiceRequestType type, string expected)
    {
        Assert.Equal(expected, OrderWorkflow.ServiceTypeLabel(type));
    }
}
