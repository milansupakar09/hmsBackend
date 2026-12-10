using HMS.Modules.Business_Objects.Accomodation_Module.DTOs;

namespace HMS.Services.Interfaces
{
    public interface IHotelRoomImageService
    {
        Task<List<HotelRoomImageDto>> UploadAsync(
            HotelRoomImageUploadDto request);

        Task<List<HotelRoomImageDto>> GetByRoomIdAsync(
            int hotelRoomId);

        Task<(byte[] Content, string ContentType)?> GetImageAsync(
            int imageId);

        Task<bool> DeleteAsync(int imageId);

        Task<bool> SetPrimaryAsync(int imageId);
    }
}
