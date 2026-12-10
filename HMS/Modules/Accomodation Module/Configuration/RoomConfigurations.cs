using HMS.Models.Business_Objects.Accomodation_Module;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HMS.Modules.Master_Objects.Accomodation_Module
{
    // All room kinds live in the one "Rooms" table (table-per-hierarchy).
    // The "RoomKind" column says which class each row is.
    public class RoomConfiguration : IEntityTypeConfiguration<RoomModel>
    {
        public const string Discriminator = "RoomKind";

        public void Configure(EntityTypeBuilder<RoomModel> builder)
        {
            builder.ToTable("Rooms");

            builder.Property(r => r.RoomNumber).IsRequired().HasMaxLength(20);
            builder.HasIndex(r => r.RoomNumber).IsUnique();
            builder.Property(r => r.PricePerNight).HasPrecision(18, 2);

            builder.HasDiscriminator<string>(Discriminator)
                   .HasValue<RoomModel>(RoomKinds.Room)
                   .HasValue<BedRoomModel>(RoomKinds.BedRoom)
                   .HasValue<MeetingHallModel>(RoomKinds.MeetingHall)
                   .HasValue<PartyHallModel>(RoomKinds.PartyHall)
                   .HasValue<RestaurantModel>(RoomKinds.Restaurant);
            builder.Property<string>(Discriminator).HasMaxLength(20);
        }
    }

    // Sibling classes that declare the same property share one column instead of getting
    // "BedRoomModel_ChairCount", "MeetingHallModel_ChairCount", ...
    public class BedRoomConfiguration : IEntityTypeConfiguration<BedRoomModel>
    {
        public void Configure(EntityTypeBuilder<BedRoomModel> builder)
        {
            builder.Property(r => r.ChairCount).HasColumnName("ChairCount");
            builder.Property(r => r.TableCount).HasColumnName("TableCount");
        }
    }

    public class MeetingHallConfiguration : IEntityTypeConfiguration<MeetingHallModel>
    {
        public void Configure(EntityTypeBuilder<MeetingHallModel> builder)
        {
            builder.Property(r => r.ChairCount).HasColumnName("ChairCount");
            builder.Property(r => r.TableCount).HasColumnName("TableCount");
        }
    }

    public class PartyHallConfiguration : IEntityTypeConfiguration<PartyHallModel>
    {
        public void Configure(EntityTypeBuilder<PartyHallModel> builder)
        {
            builder.Property(r => r.ChairCount).HasColumnName("ChairCount");
            builder.Property(r => r.TableCount).HasColumnName("TableCount");
        }
    }

    public class RestaurantConfiguration : IEntityTypeConfiguration<RestaurantModel>
    {
        public void Configure(EntityTypeBuilder<RestaurantModel> builder)
        {
            builder.Property(r => r.ChairCount).HasColumnName("ChairCount");
            builder.Property(r => r.TableCount).HasColumnName("TableCount");
            builder.Property(r => r.Cuisine).HasMaxLength(100);
        }
    }

    public class RoomImageConfiguration : IEntityTypeConfiguration<RoomImageModel>
    {
        public void Configure(EntityTypeBuilder<RoomImageModel> builder)
        {
            // RoomId is the foreign key (EF would otherwise invent a separate "HotelRoomId" column)
            builder.HasOne(i => i.HotelRoom)
                   .WithMany()
                   .HasForeignKey(i => i.RoomId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public static class RoomKinds
    {
        public const string Room = "Room";
        public const string BedRoom = "BedRoom";
        public const string MeetingHall = "MeetingHall";
        public const string PartyHall = "PartyHall";
        public const string Restaurant = "Restaurant";
    }
}
