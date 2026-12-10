namespace HMS.Modules.Security_Objects
{
    public record DefaultRole(string Name, string Description, string[] Permissions);

    // Roles created the first time the app starts (when they don't exist yet).
    // After that, roles and their permissions live in the database and are
    // managed through /api/roles; editing this list does not change existing roles.
    public static class Roles
    {
        // System role: always has every permission and can't be edited or deleted
        public const string Admin = "Admin";

        // Given to logins created for hotel guests (api/customers/{id}/login).
        // Has no staff permissions; customers use api/customers/me.
        public const string Customer = "Customer";

        public static readonly IReadOnlyList<DefaultRole> Defaults = new[]
        {
            new DefaultRole(Admin, "Full access to everything", Array.Empty<string>()), // gets all permissions automatically

            new DefaultRole("Manager", "Manages rooms, images and customers, can view users", new[]
            {
                Permissions.Rooms.View, Permissions.Rooms.Create, Permissions.Rooms.Update,
                Permissions.RoomImages.View, Permissions.RoomImages.Manage,
                Permissions.Customers.View, Permissions.Customers.Create, Permissions.Customers.Update, Permissions.Customers.Delete,
                Permissions.Bookings.View, Permissions.Bookings.Create, Permissions.Bookings.Update, Permissions.Bookings.Delete,
                Permissions.Bookings.Discount,
                Permissions.Payments.View, Permissions.Payments.Create, Permissions.Payments.Refund,
                Permissions.Charges.View, Permissions.Charges.Create, Permissions.Charges.Delete,
                Permissions.Invoices.View, Permissions.Invoices.Create, Permissions.Invoices.CreditNote, Permissions.Invoices.DebitNote,
                Permissions.Reports.Gst, Permissions.Purchases.View, Permissions.Purchases.Manage,
                Permissions.Notifications.View, Permissions.Notifications.Manage,
                Permissions.Restaurant.Menu, Permissions.Restaurant.Orders, Permissions.Restaurant.Kitchen, Permissions.Restaurant.Reports,
                Permissions.Restaurant.Discount,
                Permissions.Users.View
            }),

            new DefaultRole("Receptionist", "Front desk: rooms, customers and bookings", new[]
            {
                Permissions.Rooms.View, Permissions.RoomImages.View,
                Permissions.Customers.View, Permissions.Customers.Create, Permissions.Customers.Update,
                Permissions.Bookings.View, Permissions.Bookings.Create, Permissions.Bookings.Update,
                Permissions.Payments.View, Permissions.Payments.Create,
                Permissions.Charges.View, Permissions.Charges.Create,
                Permissions.Invoices.View, Permissions.Invoices.Create
            }),

            new DefaultRole("Housekeeping", "Views rooms and bookings", new[]
            {
                Permissions.Rooms.View, Permissions.RoomImages.View,
                Permissions.Bookings.View
            }),

            new DefaultRole("Restaurant", "Restaurant / room service staff: orders, kitchen, food bills", new[]
            {
                Permissions.Bookings.View, Permissions.Charges.View, Permissions.Charges.Create,
                Permissions.Restaurant.Orders, Permissions.Restaurant.Kitchen
            }),

            new DefaultRole("Accountant", "Purchases, ITC and GST returns; read-only on sales", new[]
            {
                Permissions.Purchases.View, Permissions.Purchases.Manage, Permissions.Reports.Gst,
                Permissions.Invoices.View, Permissions.Payments.View
            }),

            new DefaultRole(Customer, "Hotel guest with a login", Array.Empty<string>())
        };
    }
}
