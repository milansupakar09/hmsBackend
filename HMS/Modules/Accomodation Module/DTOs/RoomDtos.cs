using System.ComponentModel.DataAnnotations;
using HMS.Models.AccomodationModule;

namespace HMS.Models.Business_Objects.Accomodation_Module.DTOs
{
    // ---------- Requests (body for POST and PUT) ----------

    // Fields every room kind has
    public abstract class RoomRequestBase
    {
        [Required]
        [StringLength(20)]
        public string RoomNumber { get; set; } = string.Empty;

        [EnumDataType(typeof(VentilationType))]
        public VentilationType? VentilationType { get; set; }

        [Range(1, 1000)]
        public int? GuestCapacity { get; set; }

        [Range(0, 50)]
        public int? LedScreen { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsReady { get; set; }

        // Price per night (per day for halls); rooms with no price can't be booked
        [Required]
        [Range(typeof(decimal), "0", "10000000")]
        public decimal? PricePerNight { get; set; }
    }

    // api/rooms: rooms that have no special kind (offices, restaurants)
    public class RoomRequestDto : RoomRequestBase
    {
        [EnumDataType(typeof(RoomCategory))]
        public RoomCategory Category { get; set; } = RoomCategory.OfficeRoom;
    }

    // api/bedrooms
    public class BedRoomRequestDto : RoomRequestBase
    {
        [Range(1, 20)]
        public int? BedCount { get; set; }

        [Range(0, 50)]
        public int? TableCount { get; set; }

        [Range(0, 100)]
        public int? ChairCount { get; set; }
    }

    // api/meeting-halls
    public class MeetingHallRequestDto : RoomRequestBase
    {
        [Range(0, 1000)]
        public int? ChairCount { get; set; }

        [Range(0, 500)]
        public int? TableCount { get; set; }

        [Range(0, 50)]
        public int? Projector { get; set; }
    }

    // api/party-halls
    public class PartyHallRequestDto : RoomRequestBase
    {
        [Range(0, 5000)]
        public int? ChairCount { get; set; }

        [Range(0, 1000)]
        public int? TableCount { get; set; }
    }

    // api/restaurants  (pricePerNight: 0 unless the venue can also be hired for private events)
    public class RestaurantRequestDto : RoomRequestBase
    {
        [Range(0, 2000)]
        public int? ChairCount { get; set; }

        [Range(0, 500)]
        public int? TableCount { get; set; }

        [StringLength(100)]
        public string? Cuisine { get; set; }

        // "07:00" / "23:00"; leave both empty for always open. Closing after midnight is fine (18:00 - 01:00).
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }

        public bool RoomServiceAvailable { get; set; } = true;
    }

    // ---------- Responses (what the API returns) ----------

    public class RoomResponseDto
    {
        public int Id { get; set; }
        public string RoomNumber { get; set; } = string.Empty;
        public RoomCategory Category { get; set; }
        public VentilationType? VentilationType { get; set; }
        public int? GuestCapacity { get; set; }
        public int? LedScreen { get; set; }
        public bool IsActive { get; set; }
        public bool IsReady { get; set; }
        public decimal PricePerNight { get; set; }
    }

    public class BedRoomResponseDto : RoomResponseDto
    {
        public int? BedCount { get; set; }
        public int? TableCount { get; set; }
        public int? ChairCount { get; set; }
    }

    public class MeetingHallResponseDto : RoomResponseDto
    {
        public int? ChairCount { get; set; }
        public int? TableCount { get; set; }
        public int? Projector { get; set; }
    }

    public class PartyHallResponseDto : RoomResponseDto
    {
        public int? ChairCount { get; set; }
        public int? TableCount { get; set; }
    }

    public class RestaurantResponseDto : RoomResponseDto
    {
        public int? ChairCount { get; set; }
        public int? TableCount { get; set; }
        public string? Cuisine { get; set; }
        public TimeOnly? OpensAt { get; set; }
        public TimeOnly? ClosesAt { get; set; }
        public bool RoomServiceAvailable { get; set; }
    }

    // ---------- Mapping ----------

    public static class RoomMappings
    {
        // Rooms
        public static RoomResponseDto ToResponse(this RoomModel m) => Fill(new RoomResponseDto(), m);

        public static void ApplyTo(this RoomRequestDto dto, RoomModel m)
        {
            ApplyCommon(dto, m);
            m.Category = dto.Category;
        }

        // Bedrooms
        public static BedRoomResponseDto ToResponse(this BedRoomModel m)
        {
            var r = Fill(new BedRoomResponseDto(), m);
            r.BedCount = m.BedCount;
            r.TableCount = m.TableCount;
            r.ChairCount = m.ChairCount;
            return r;
        }

        public static void ApplyTo(this BedRoomRequestDto dto, BedRoomModel m)
        {
            ApplyCommon(dto, m);
            m.Category = RoomCategory.Bedroom;
            m.BedCount = dto.BedCount;
            m.TableCount = dto.TableCount;
            m.ChairCount = dto.ChairCount;
        }

        // Meeting halls
        public static MeetingHallResponseDto ToResponse(this MeetingHallModel m)
        {
            var r = Fill(new MeetingHallResponseDto(), m);
            r.ChairCount = m.ChairCount;
            r.TableCount = m.TableCount;
            r.Projector = m.Projector;
            return r;
        }

        public static void ApplyTo(this MeetingHallRequestDto dto, MeetingHallModel m)
        {
            ApplyCommon(dto, m);
            m.Category = RoomCategory.MeetingRoom;
            m.ChairCount = dto.ChairCount;
            m.TableCount = dto.TableCount;
            m.Projector = dto.Projector;
        }

        // Party halls
        public static PartyHallResponseDto ToResponse(this PartyHallModel m)
        {
            var r = Fill(new PartyHallResponseDto(), m);
            r.ChairCount = m.ChairCount;
            r.TableCount = m.TableCount;
            return r;
        }

        public static void ApplyTo(this PartyHallRequestDto dto, PartyHallModel m)
        {
            ApplyCommon(dto, m);
            m.Category = RoomCategory.HallRoom;
            m.ChairCount = dto.ChairCount;
            m.TableCount = dto.TableCount;
        }

        // Restaurants
        public static RestaurantResponseDto ToResponse(this RestaurantModel m)
        {
            var r = Fill(new RestaurantResponseDto(), m);
            r.ChairCount = m.ChairCount;
            r.TableCount = m.TableCount;
            r.Cuisine = m.Cuisine;
            r.OpensAt = m.OpensAt;
            r.ClosesAt = m.ClosesAt;
            r.RoomServiceAvailable = m.RoomServiceAvailable;
            return r;
        }

        public static void ApplyTo(this RestaurantRequestDto dto, RestaurantModel m)
        {
            ApplyCommon(dto, m);
            m.Category = RoomCategory.RestaurantRoom;
            m.ChairCount = dto.ChairCount;
            m.TableCount = dto.TableCount;
            m.Cuisine = string.IsNullOrWhiteSpace(dto.Cuisine) ? null : dto.Cuisine.Trim();
            m.OpensAt = dto.OpensAt;
            m.ClosesAt = dto.ClosesAt;
            m.RoomServiceAvailable = dto.RoomServiceAvailable;
        }

        // Shared parts
        private static T Fill<T>(T r, RoomModel m) where T : RoomResponseDto
        {
            r.Id = m.Id;
            r.RoomNumber = m.RoomNumber;
            r.Category = m.Category;
            r.VentilationType = m.ventilationType;
            r.GuestCapacity = m.GuestCapacity;
            r.LedScreen = m.LedScreen;
            r.IsActive = m.IsActive;
            r.IsReady = m.IsReady;
            r.PricePerNight = m.PricePerNight;
            return r;
        }

        private static void ApplyCommon(RoomRequestBase dto, RoomModel m)
        {
            m.RoomNumber = dto.RoomNumber.Trim();
            m.ventilationType = dto.VentilationType;
            m.GuestCapacity = dto.GuestCapacity;
            m.LedScreen = dto.LedScreen;
            m.IsActive = dto.IsActive;
            m.IsReady = dto.IsReady;
            m.PricePerNight = Math.Round(dto.PricePerNight ?? 0, 2);
        }
    }
}
