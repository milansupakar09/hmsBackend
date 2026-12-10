using HMS.Models.AccomodationModule;
using HMS.Models.BaseObjects;

namespace HMS.Models.Business_Objects.Accomodation_Module
{
    // A restaurant / dining venue of the hotel (stored with the other room kinds; Category = RestaurantRoom).
    // Menu, tables and orders live in the Restaurant Module.
    public class RestaurantModel : RoomModel
    {

        public int? ChairCount { get; set; }

        public int? TableCount { get; set; }

        public string? Cuisine { get; set; }          // "North Indian, Chinese"

        public TimeOnly? OpensAt { get; set; }

        public TimeOnly? ClosesAt { get; set; }        // may be after midnight, e.g. opens 18:00, closes 01:00

        public bool RoomServiceAvailable { get; set; } = true;

        // Open now? (no hours set = always open)
        public bool IsOpenAt(TimeOnly time) =>
            OpensAt is not TimeOnly open || ClosesAt is not TimeOnly close ? true
            : open <= close ? time >= open && time < close
            : time >= open || time < close;           // over midnight

    }
}
