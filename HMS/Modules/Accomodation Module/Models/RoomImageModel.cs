using HMS.Models;
using HMS.Models.BaseObjects;

namespace HMS.Models.Business_Objects.Accomodation_Module
{
    public class RoomImageModel: BaseObject
    {
        public int Id { get; set; }

        

        public string ImageName { get; set; } = string.Empty;

        // Relative path inside secure storage
        public string ImagePath { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public bool IsPrimary { get; set; }

        public int DisplayOrder { get; set; }

        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;

        public int RoomId { get; set; }

        public RoomModel HotelRoom { get; set; } = null!;
    }
}

