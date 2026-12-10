namespace HMS.Services
{
    public class FileStorageSettings
    {
        public string HotelRoomImagePath { get; set; } =
            @"D:\HotelAppStorage\HotelRooms";

        public int MaxFileSizeInMB { get; set; } = 5;

        public int MaxFilesPerUpload { get; set; } = 10;
    }
}
