namespace TableAndTaste.Web.Models;

public static class DemoDashboardData
{
    public static DashboardViewModel Create()
    {
        return new DashboardViewModel(
            GreetingName: "Aarati",
            ServiceDate: "Thursday, 3 December",
            ServiceNote: "Lunch and dinner service · 10:00 am – 9:00 pm · Birtamode, Jhapa",
            Stats:
            [
                new StatCard(Label: "Today's Revenue", Value: "Rs. 84,200", Note: "+12.4% vs last Thursday", Icon: "currency-rupee", Trend: "12.4%"),
                new StatCard(Label: "Total Orders", Value: "42", Note: "+6.2% vs last week", Icon: "shopping-cart", Trend: "6.2%"),
                new StatCard(Label: "Table Occupancy", Value: "82%", Note: "18 of 22 tables seated", Icon: "armchair", Trend: "4.2%", IsDown: true),
                new StatCard(Label: "Pending Orders", Value: "3", Note: "Sample placeholder · 2 delayed", Icon: "clock")
            ],
            Revenue: new RevenueOverview(
                Bars:
                [
                    new RevenueBar("Sun", "Rs. 58k", 58, 50),
                    new RevenueBar("Mon", "Rs. 64k", 64, 56),
                    new RevenueBar("Tue", "Rs. 71k", 71, 61),
                    new RevenueBar("Wed", "Rs. 84k", 84, 74),
                    new RevenueBar("Thu", "Rs. 96k", 96, 88),
                    new RevenueBar("Fri", "Rs. 101k", 100, 92),
                    new RevenueBar("Sat", "Rs. 72k", 72, 68)
                ],
                Change: "+9.2%",
                WeekToDate: "Rs. 546k",
                Target: "Rs. 580k"),
            Reservations:
            [
                new ReservationRow("Suman Rai", "SR", 2, "6:00 PM", "Table 4", "Window seat · anniversary", "Confirmed", "is-confirmed"),
                new ReservationRow("Binita Karki", "BK", 4, "6:15 PM", "Table 9", "No chilli, please", "Seated", "is-seated"),
                new ReservationRow("Prakash Shah", "PS", 6, "7:00 PM", "Table 12", "Birthday · cake at 8", "Confirmed", "is-confirmed"),
                new ReservationRow("Ramesh Gurung", "RG", 2, "7:15 PM", "Counter 2", "Walk-in", "Seated", "is-seated"),
                new ReservationRow("Anita Thapa", "AT", 3, "7:45 PM", "Table 7", "High chair requested", "Pending", string.Empty),
                new ReservationRow("Dipesh Limbu", "DL", 8, "8:00 PM", "Family cabin", "Thakali set for group", "Confirmed", "is-confirmed")
            ],
            PopularDishes:
            [
                new PopularDish("Steamed chicken momo", "Momo", 42, "Rs. 9,240", "dish-momo.jpg"),
                new PopularDish("Thakali khana set", "Thali", 38, "Rs. 20,900", "dish-thakali.jpg"),
                new PopularDish("Chicken chowmein", "Noodles", 26, "Rs. 7,280", "dish-chowmein.jpg")
            ],
            Floor: new FloorOverview(
                Available: 4,
                Occupied: 13,
                Reserved: 3,
                PaymentPending: 2,
                Zones:
                [
                    new FloorZone("Main hall", 9, 12, "is-busy"),
                    new FloorZone("Family cabins", 4, 5, "is-good"),
                    new FloorZone("Counter seating", 3, 3, "is-busy"),
                    new FloorZone("Outdoor seating", 2, 2, "is-good")
                ]),
            Orders: new OrderPipeline(
                Stages:
                [
                    new OrderStage("New", 6, "is-new", "shopping-cart"),
                    new OrderStage("Preparing", 9, "is-preparing", "chef-hat"),
                    new OrderStage("Ready", 4, "is-ready", "bell"),
                    new OrderStage("Served", 23, "is-served", "check")
                ],
                Delayed: 2,
                NeedsAttention: 3),
            Attention:
            [
                new AttentionItem("High", "is-high", "clock", "Delayed orders", "2 orders are running more than 10 minutes over target.", "Kitchen · updated 3 min ago", "#"),
                new AttentionItem("High", "is-high", "credit-card", "Pending bills", "2 tables are waiting to settle payment.", "Billing · Rs. 3,420 open", "#"),
                new AttentionItem("Medium", "is-medium", "leaf", "Low stock", "Chicken stock and tomatoes are below reorder level.", "Inventory · 2 ingredients", "#"),
                new AttentionItem("Medium", "is-medium", "chef-hat", "Unavailable item", "Chicken chowmein is marked unavailable.", "Menu · 1 item", "#"),
                new AttentionItem("Low", "is-low", "calendar-event", "Reservation needs a table", "1 booking at 7:45 PM is still unassigned.", "Reservations · 1 booking", "#")
            ],
            StaffActivity: new StaffActivityOverview(
                Staff:
                [
                    new StaffMember("Aarati Sharma", "AS", "Floor Manager", "10:00 – 21:00", "On duty", "is-confirmed"),
                    new StaffMember("Bikash Thapa", "BT", "Head Chef", "09:30 – 20:00", "On duty", "is-confirmed"),
                    new StaffMember("Kiran Poudel", "KP", "Cashier", "12:00 – 21:00", "On duty", "is-confirmed"),
                    new StaffMember("Sita Rai", "SR", "Server", "11:00 – 19:00", "On break", string.Empty)
                ],
                Activity:
                [
                    new ActivityItem("users", "Aarati marked Table 9 as seated.", "2 min ago"),
                    new ActivityItem("calendar-plus", "Suman Rai booked a table for 2.", "8 min ago"),
                    new ActivityItem("credit-card", "Rs. 1,860 closed on Table 4.", "14 min ago"),
                    new ActivityItem("chef-hat", "Kitchen marked Chicken chowmein as sold out.", "22 min ago"),
                    new ActivityItem("armchair", "Family cabin set for 8 at 8:00 PM.", "35 min ago")
                ]),
            QuickActions:
            [
                new QuickAction("New reservation", "calendar-plus", "#"),
                new QuickAction("New order", "shopping-cart", "#"),
                new QuickAction("Add menu item", "tools-kitchen-2", "#"),
                new QuickAction("View dining floor", "armchair", "#"),
                new QuickAction("View pending bills", "credit-card", "#")
            ]);
    }
}
