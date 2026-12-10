namespace HMS.Data
{
    using HMS.Models.Business_Objects.Accomodation_Module;
    using HMS.Modules.Master_Objects.Customer_Objects;
    using HMS.Modules.Purchase_Objects;
    using HMS.Modules.Security_Objects;
    using HMS.Modules.Transaction_Objects;
    using HMS.Services;
    using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
    using Microsoft.EntityFrameworkCore;

    // IdentityDbContext adds the AspNetUsers, AspNetRoles, AspNetUserRoles, ... tables
    public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>, IDbContextService
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<RoomModel> Rooms { get; set; } = null!;

        public DbSet<RoomImageModel> HotelRoomImages { get; set; } = null!;

        public DbSet<CustomerModel> Customers { get; set; } = null!;

        public DbSet<BookingModel> Bookings { get; set; } = null!;

        public DbSet<PaymentModel> Payments { get; set; } = null!;

        public DbSet<InvoiceModel> Invoices { get; set; } = null!;

        public DbSet<CreditNoteModel> CreditNotes { get; set; } = null!;

        public DbSet<DebitNoteModel> DebitNotes { get; set; } = null!;

        public DbSet<ChargeModel> Charges { get; set; } = null!;

        public DbSet<SupplierModel> Suppliers { get; set; } = null!;
        public DbSet<PurchaseBillModel> PurchaseBills { get; set; } = null!;

        public DbSet<Modules.Notification_Objects.NotificationModel> Notifications { get; set; } = null!;

        // Restaurant Module
        public DbSet<Modules.Restaurant_Module.MenuItemModel> MenuItems { get; set; } = null!;
        public DbSet<Modules.Restaurant_Module.RestaurantTableModel> RestaurantTables { get; set; } = null!;
        public DbSet<Modules.Restaurant_Module.RestaurantOrderModel> RestaurantOrders { get; set; } = null!;

        // Roles, Users and UserRoles come from IdentityDbContext
        public DbSet<PermissionModel> Permissions { get; set; } = null!;
        public DbSet<RolePermissionModel> RolePermissions { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Must run first: configures the Identity tables
            base.OnModelCreating(modelBuilder);

            // Picks up every IEntityTypeConfiguration<T> class in this assembly
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }
    }
}
