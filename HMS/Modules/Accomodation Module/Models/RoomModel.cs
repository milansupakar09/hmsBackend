using HMS.Models.AccomodationModule;
using HMS.Models.BaseObjects;

namespace HMS.Models.Business_Objects.Accomodation_Module
{
    public class RoomModel:BaseObject
    {
        public string RoomNumber { get; set; }
        public RoomCategory Category { get; set; }

        public VentilationType? ventilationType { get; set; }

        public int? GuestCapacity { get; set; }

        public int? LedScreen { get; set; }

        public bool IsActive { get; set; }

        public bool IsReady { get; set; }

        // Current price per night (per day for halls). Bookings copy it when made,
        // so changing it later doesn't change existing bookings.
        public decimal PricePerNight { get; set; }

        

    }
}
