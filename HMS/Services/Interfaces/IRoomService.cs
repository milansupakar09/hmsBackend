using HMS.Models.Business_Objects.Accomodation_Module.DTOs;

namespace HMS.Services
{
    // CRUD shared by every room kind. Errors:
    //   InvalidOperationException -> 409 (room number already used)
    //   ArgumentException         -> 400 (invalid value, e.g. a category that has its own endpoint)
    public interface IRoomTypeService<TRequest, TResponse>
    {
        Task<List<TResponse>> GetAllAsync(CancellationToken ct = default);

        Task<TResponse?> GetByIdAsync(int id, CancellationToken ct = default);

        Task<TResponse> CreateAsync(TRequest request, CancellationToken ct = default);

        // Returns null when no room of this kind has this id.
        Task<TResponse?> UpdateAsync(int id, TRequest request, CancellationToken ct = default);

        // Returns false when no room of this kind has this id.
        Task<bool> DeleteAsync(int id, CancellationToken ct = default);
    }

    public interface IRoomService : IRoomTypeService<RoomRequestDto, RoomResponseDto> { }
    public interface IBedRoomService : IRoomTypeService<BedRoomRequestDto, BedRoomResponseDto> { }
    public interface IMeetingHallService : IRoomTypeService<MeetingHallRequestDto, MeetingHallResponseDto> { }
    public interface IPartyHallService : IRoomTypeService<PartyHallRequestDto, PartyHallResponseDto> { }
    public interface IRestaurantService : IRoomTypeService<RestaurantRequestDto, RestaurantResponseDto> { }
}
