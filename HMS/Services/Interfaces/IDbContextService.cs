namespace HMS.Services
{
    using HMS.Models.Business_Objects.Accomodation_Module;
    using HMS.Modules.Master_Objects.Customer_Objects;
    using HMS.Modules.Purchase_Objects;
    using HMS.Modules.Security_Objects;
    using HMS.Modules.Transaction_Objects;
    using Microsoft.AspNetCore.Identity;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore.Infrastructure;

    // Users are handled by ASP.NET Identity's UserManager; roles by RoleManager plus the sets below.
    public interface IDbContextService
    {
        DbSet<RoomModel> Rooms { get; }
        DbSet<CustomerModel> Customers { get; }
        DbSet<BookingModel> Bookings { get; }
        DbSet<PaymentModel> Payments { get; }
        DbSet<InvoiceModel> Invoices { get; }
        DbSet<CreditNoteModel> CreditNotes { get; }
        DbSet<DebitNoteModel> DebitNotes { get; }
        DbSet<ChargeModel> Charges { get; }
        DbSet<SupplierModel> Suppliers { get; }
        DbSet<PurchaseBillModel> PurchaseBills { get; }
        DbSet<Modules.Notification_Objects.NotificationModel> Notifications { get; }
        DbSet<Modules.Restaurant_Module.MenuItemModel> MenuItems { get; }
        DbSet<Modules.Restaurant_Module.RestaurantTableModel> RestaurantTables { get; }
        DbSet<Modules.Restaurant_Module.RestaurantOrderModel> RestaurantOrders { get; }

        DbSet<ApplicationRole> Roles { get; }
        DbSet<IdentityUserRole<int>> UserRoles { get; }
        DbSet<PermissionModel> Permissions { get; }
        DbSet<RolePermissionModel> RolePermissions { get; }

        // Any entity set, e.g. Set<BedRoomModel>() (DbContext already provides this)
        DbSet<TEntity> Set<TEntity>() where TEntity : class;

        // For transactions spanning several saves (e.g. customer + login)
        DatabaseFacade Database { get; }

        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}
