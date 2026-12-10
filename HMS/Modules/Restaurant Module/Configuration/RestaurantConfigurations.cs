using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Restaurant_Module
{
    public class MenuItemConfiguration : IEntityTypeConfiguration<MenuItemModel>
    {
        public void Configure(EntityTypeBuilder<MenuItemModel> b)
        {
            b.ToTable("MenuItems", t => t.HasCheckConstraint("CK_MenuItems_Price", "[Price] > 0"));
            b.Property(x => x.Name).IsRequired().HasMaxLength(100);
            b.Property(x => x.Category).IsRequired().HasMaxLength(50);
            b.Property(x => x.Description).HasMaxLength(300);
            b.Property(x => x.Price).HasPrecision(18, 2);

            b.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.RestaurantId, x.Name }).IsUnique();
        }
    }

    public class RestaurantTableConfiguration : IEntityTypeConfiguration<RestaurantTableModel>
    {
        public void Configure(EntityTypeBuilder<RestaurantTableModel> b)
        {
            b.ToTable("RestaurantTables", t => t.HasCheckConstraint("CK_RestaurantTables_Seats", "[Seats] > 0"));
            b.Property(x => x.TableNumber).IsRequired().HasMaxLength(10);

            b.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.RestaurantId, x.TableNumber }).IsUnique();
        }
    }

    public class RestaurantOrderConfiguration : IEntityTypeConfiguration<RestaurantOrderModel>
    {
        public void Configure(EntityTypeBuilder<RestaurantOrderModel> b)
        {
            b.ToTable("RestaurantOrders");
            b.Property(x => x.Type).HasConversion<string>().HasMaxLength(15);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(15);
            b.Property(x => x.Settlement).HasConversion<string>().HasMaxLength(15);
            b.Property(x => x.GuestName).HasMaxLength(100);
            b.Property(x => x.Notes).HasMaxLength(300);
            b.Property(x => x.PaymentMethod).HasMaxLength(20);
            b.Property(x => x.PaymentReference).HasMaxLength(100);
            b.Property(x => x.CancelReason).HasMaxLength(200);
            foreach (var p in new[] { nameof(RestaurantOrderModel.TaxableAmount), nameof(RestaurantOrderModel.CgstAmount),
                                      nameof(RestaurantOrderModel.SgstAmount), nameof(RestaurantOrderModel.TotalAmount),
                                      nameof(RestaurantOrderModel.DiscountValue), nameof(RestaurantOrderModel.FoodAmount),
                                      nameof(RestaurantOrderModel.DiscountAmount), nameof(RestaurantOrderModel.ServiceChargeAmount) })
                b.Property(p).HasPrecision(18, 2);
            b.Property(x => x.ServiceChargePercent).HasPrecision(5, 2);
            b.Property(x => x.DiscountType).HasConversion<string>().HasMaxLength(10);
            b.Property(x => x.DiscountReason).HasMaxLength(200);

            // Restrict: order history keeps the restaurant/table/booking
            b.HasOne(x => x.Restaurant).WithMany().HasForeignKey(x => x.RestaurantId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.Table).WithMany().HasForeignKey(x => x.TableId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Transaction_Objects.BookingModel>().WithMany().HasForeignKey(x => x.BookingId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Transaction_Objects.InvoiceModel>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
            b.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => new { x.RestaurantId, x.Status });
            b.HasIndex(x => x.CreatedOn);
        }
    }

    public class RestaurantOrderItemConfiguration : IEntityTypeConfiguration<RestaurantOrderItemModel>
    {
        public void Configure(EntityTypeBuilder<RestaurantOrderItemModel> b)
        {
            b.ToTable("RestaurantOrderItems", t => t.HasCheckConstraint("CK_RestaurantOrderItems_Quantity", "[Quantity] > 0"));
            b.Property(x => x.Name).IsRequired().HasMaxLength(100);
            b.Property(x => x.UnitPrice).HasPrecision(18, 2);
            b.Property(x => x.Notes).HasMaxLength(200);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(15);
            b.Ignore(x => x.Amount);

            // Menu items that were ordered can't be deleted (switch IsAvailable off instead)
            b.HasOne(x => x.MenuItem).WithMany().HasForeignKey(x => x.MenuItemId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(x => x.Status);
        }
    }
}
