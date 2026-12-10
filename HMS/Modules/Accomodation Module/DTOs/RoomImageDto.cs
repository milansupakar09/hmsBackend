namespace HMS.Modules.Business_Objects.Accomodation_Module.DTOs
{
    public class HotelRoomImageDto
    {
        public int Id { get; set; }

        public int HotelRoomId { get; set; }

        public string ImageName { get; set; } = string.Empty;

        public string ContentType { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public bool IsPrimary { get; set; }

        public int DisplayOrder { get; set; }

        public string ImageUrl { get; set; } = string.Empty;

        public DateTime CreatedOn { get; set; }
    }
    public class HotelRoomImageUploadDto
    {
        public int HotelRoomId { get; set; }

        public List<IFormFile> Images { get; set; } = [];

        public bool IsPrimary { get; set; }
    }
}
