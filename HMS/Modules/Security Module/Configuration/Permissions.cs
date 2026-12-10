namespace HMS.Modules.Security_Objects
{
    public record PermissionDefinition(string Name, string Group, string Description);

    // Every permission the code checks with [HasPermission(...)].
    // Rows in the Permissions table are synced from Permissions.All at startup,
    // so adding a constant + an entry in All is all it takes to add a permission.
    // Which ROLES get which permissions is data, managed through /api/roles.
    public static class Permissions
    {
        public static class Rooms
        {
            public const string View = "Rooms.View";
            public const string Create = "Rooms.Create";
            public const string Update = "Rooms.Update";
            public const string Delete = "Rooms.Delete";
        }

        public static class RoomImages
        {
            public const string View = "RoomImages.View";
            public const string Manage = "RoomImages.Manage";
        }

        public static class Customers
        {
            public const string View = "Customers.View";
            public const string Create = "Customers.Create";
            public const string Update = "Customers.Update";
            public const string Delete = "Customers.Delete";
        }

        public static class Bookings
        {
            public const string View = "Bookings.View";
            public const string Create = "Bookings.Create";
            public const string Update = "Bookings.Update";   // edit, check in, check out, cancel
            public const string Delete = "Bookings.Delete";
            public const string Discount = "Bookings.Discount";
        }

        public static class Payments
        {
            public const string View = "Payments.View";
            public const string Create = "Payments.Create";
            public const string Refund = "Payments.Refund";
        }

        public static class Charges
        {
            public const string View = "Charges.View";
            public const string Create = "Charges.Create";
            public const string Delete = "Charges.Delete";
        }

        public static class Invoices
        {
            public const string View = "Invoices.View";
            public const string Create = "Invoices.Create";
            public const string CreditNote = "Invoices.CreditNote";
            public const string DebitNote = "Invoices.DebitNote";
        }

        public static class Purchases
        {
            public const string View = "Purchases.View";
            public const string Manage = "Purchases.Manage";
        }

        public static class Restaurant
        {
            public const string Menu = "Restaurant.Menu";         // menu items, tables
            public const string Orders = "Restaurant.Orders";     // take, settle and cancel orders
            public const string Kitchen = "Restaurant.Kitchen";   // kitchen board, item status, sold-out
            public const string Reports = "Restaurant.Reports";   // sales report
            public const string Discount = "Restaurant.Discount"; // discounts on restaurant bills
        }

        public static class Notifications
        {
            public const string View = "Notifications.View";
            public const string Manage = "Notifications.Manage";
        }

        public static class Reports
        {
            public const string Gst = "Reports.Gst";
        }

        public static class Users
        {
            public const string View = "Users.View";
            public const string Manage = "Users.Manage";
        }

        public static class Roles
        {
            public const string View = "Roles.View";
            public const string Manage = "Roles.Manage";
        }

        public static readonly IReadOnlyList<PermissionDefinition> All = new[]
        {
            new PermissionDefinition(Rooms.View, "Rooms", "View rooms"),
            new PermissionDefinition(Rooms.Create, "Rooms", "Create rooms"),
            new PermissionDefinition(Rooms.Update, "Rooms", "Edit rooms"),
            new PermissionDefinition(Rooms.Delete, "Rooms", "Delete rooms"),

            new PermissionDefinition(RoomImages.View, "RoomImages", "View room images"),
            new PermissionDefinition(RoomImages.Manage, "RoomImages", "Upload, delete and reorder room images"),

            new PermissionDefinition(Customers.View, "Customers", "View customers"),
            new PermissionDefinition(Customers.Create, "Customers", "Register customers and give them logins"),
            new PermissionDefinition(Customers.Update, "Customers", "Edit customers"),
            new PermissionDefinition(Customers.Delete, "Customers", "Delete customers"),

            new PermissionDefinition(Bookings.View, "Bookings", "View all bookings"),
            new PermissionDefinition(Bookings.Create, "Bookings", "Book rooms for customers"),
            new PermissionDefinition(Bookings.Update, "Bookings", "Edit, check in, check out and cancel bookings"),
            new PermissionDefinition(Bookings.Delete, "Bookings", "Delete bookings (mistakes only; use cancel normally)"),

            new PermissionDefinition(Bookings.Discount, "Bookings", "Give or remove discounts on bookings"),

            new PermissionDefinition(Payments.View, "Payments", "View payments and collection reports"),
            new PermissionDefinition(Payments.Create, "Payments", "Record payments from guests"),
            new PermissionDefinition(Payments.Refund, "Payments", "Refund money to guests"),

            new PermissionDefinition(Charges.View, "Charges", "View restaurant, damage and other charges on stays"),
            new PermissionDefinition(Charges.Create, "Charges", "Post restaurant, damage and other charges on stays"),
            new PermissionDefinition(Charges.Delete, "Charges", "Remove charges that are not yet invoiced"),

            new PermissionDefinition(Invoices.View, "Invoices", "View and print GST invoices and the GST report"),
            new PermissionDefinition(Invoices.Create, "Invoices", "Issue invoices for checked-out bookings"),
            new PermissionDefinition(Invoices.CreditNote, "Invoices", "Issue credit notes (reduce an invoice and refund)"),
            new PermissionDefinition(Invoices.DebitNote, "Invoices", "Issue debit notes (add charges to an invoice)"),

            new PermissionDefinition(Purchases.View, "Purchases", "View suppliers and purchase bills"),
            new PermissionDefinition(Purchases.Manage, "Purchases", "Record purchase bills, suppliers, ITC claims and supplier payments"),

            new PermissionDefinition(Restaurant.Menu, "Restaurant", "Manage restaurant menus and tables"),
            new PermissionDefinition(Restaurant.Orders, "Restaurant", "Take, settle and cancel restaurant orders"),
            new PermissionDefinition(Restaurant.Kitchen, "Restaurant", "Kitchen board: update item status, mark items sold out"),
            new PermissionDefinition(Restaurant.Reports, "Restaurant", "Restaurant sales reports"),
            new PermissionDefinition(Restaurant.Discount, "Restaurant", "Give or remove discounts on restaurant bills"),

            new PermissionDefinition(Notifications.View, "Notifications", "See all notifications and the email/SMS queue"),
            new PermissionDefinition(Notifications.Manage, "Notifications", "Retry failed emails/SMS and send test emails"),

            new PermissionDefinition(Reports.Gst, "Reports", "GST return summary (GSTR-1 / GSTR-3B) and CSV exports"),

            new PermissionDefinition(Users.View, "Users", "View users"),
            new PermissionDefinition(Users.Manage, "Users", "Create users, assign roles, reset passwords, activate/deactivate"),

            new PermissionDefinition(Roles.View, "Roles", "View roles and permissions"),
            new PermissionDefinition(Roles.Manage, "Roles", "Create, edit and delete roles and their permissions")
        };
    }
}
