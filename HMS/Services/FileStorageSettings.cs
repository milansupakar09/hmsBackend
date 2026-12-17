namespace HMS.Services
{
    public class FileStorageSettings
    {
        // Relative paths are resolved against the app's content root (see HotelRoomImageService)
        public string HotelRoomImagePath { get; set; } = "App_Data/room-images";

        public int MaxFileSizeInMB { get; set; } = 5;

        public int MaxFilesPerUpload { get; set; } = 10;
    }
}
