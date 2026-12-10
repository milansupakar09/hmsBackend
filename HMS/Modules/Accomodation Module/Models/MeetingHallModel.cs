using HMS.Models.AccomodationModule;
using HMS.Models.BaseObjects;

namespace HMS.Models.Business_Objects.Accomodation_Module
{
    public class MeetingHallModel:RoomModel
    {

        public int? ChairCount { get; set; }

        public int? TableCount { get; set; }

        // LedScreen comes from RoomModel

        public int? Projector { get; set; }


    }
}
