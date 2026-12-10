using HMS.Models.AccomodationModule;
using HMS.Models.BaseObjects;

namespace HMS.Models.Business_Objects.Accomodation_Module
{
    public class BedRoomModel:RoomModel
    {

        public int? BedCount { get; set; }


        public int? TableCount { get; set; }


        public int? ChairCount { get; set; }

    }
}
