using HMS.Models.AccomodationModule;
using HMS.Models.Business_Objects.Accomodation_Module;
using HMS.Models.Business_Objects.Accomodation_Module.DTOs;
using HMS.Modules.Master_Objects.Accomodation_Module;
using Microsoft.EntityFrameworkCore;

namespace HMS.Services
{
    // The CRUD logic, written once. Each room kind below only says how to map its DTOs.
    public abstract class RoomTypeService<TModel, TRequest, TResponse> : IRoomTypeService<TRequest, TResponse>
        where TModel : RoomModel, new()
        where TRequest : RoomRequestBase
    {
        protected readonly IDbContextService Db;
        private readonly ILoggerService<TModel> _logger;

        protected RoomTypeService(IDbContextService db, ILoggerService<TModel> logger)
        {
            Db = db;
            _logger = logger;
        }

        protected abstract TResponse ToResponse(TModel model);
        protected abstract void Apply(TRequest request, TModel model);

        // Set<BedRoomModel>() already returns only bedrooms; plain rooms override this
        protected virtual IQueryable<TModel> Query() => Db.Set<TModel>();

        // Extra checks before saving (e.g. allowed categories)
        protected virtual void Validate(TRequest request) { }

        // Extra checks before deleting (throw InvalidOperationException to refuse)
        protected virtual Task EnsureCanDeleteAsync(int id, CancellationToken ct) => Task.CompletedTask;

        public async Task<List<TResponse>> GetAllAsync(CancellationToken ct = default)
        {
            var rooms = await Query().AsNoTracking().OrderBy(r => r.RoomNumber).ToListAsync(ct);
            return rooms.Select(ToResponse).ToList();
        }

        public async Task<TResponse?> GetByIdAsync(int id, CancellationToken ct = default)
        {
            var room = await Query().AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
            return room is null ? default : ToResponse(room);
        }

        public async Task<TResponse> CreateAsync(TRequest request, CancellationToken ct = default)
        {
            Validate(request);
            await EnsureRoomNumberFreeAsync(request.RoomNumber, null, ct);

            var room = new TModel();
            Apply(request, room);
            Db.Set<TModel>().Add(room);
            await Db.SaveChangesAsync(ct);

            _logger.LogInformation($"{typeof(TModel).Name} {room.RoomNumber} created with id {room.Id}");
            return ToResponse(room);
        }

        public async Task<TResponse?> UpdateAsync(int id, TRequest request, CancellationToken ct = default)
        {
            var room = await Query().FirstOrDefaultAsync(r => r.Id == id, ct);
            if (room is null) return default;

            Validate(request);
            await EnsureRoomNumberFreeAsync(request.RoomNumber, id, ct);

            Apply(request, room);
            await Db.SaveChangesAsync(ct);

            _logger.LogInformation($"{typeof(TModel).Name} {id} updated");
            return ToResponse(room);
        }

        public async Task<bool> DeleteAsync(int id, CancellationToken ct = default)
        {
            var room = await Query().FirstOrDefaultAsync(r => r.Id == id, ct);
            if (room is null) return false;

            if (await Db.Bookings.AnyAsync(b => b.RoomId == id, ct))
                throw new InvalidOperationException("Room has bookings and can't be deleted. Set IsActive to false instead.");
            await EnsureCanDeleteAsync(id, ct);

            Db.Set<TModel>().Remove(room);
            await Db.SaveChangesAsync(ct);

            _logger.LogInformation($"{typeof(TModel).Name} {id} deleted");
            return true;
        }

        // Room numbers are unique across ALL kinds (a bedroom and a hall can't both be "101")
        private async Task EnsureRoomNumberFreeAsync(string roomNumber, int? excludeId, CancellationToken ct)
        {
            var number = roomNumber.Trim();
            if (await Db.Rooms.AnyAsync(r => r.RoomNumber == number && (excludeId == null || r.Id != excludeId), ct))
                throw new InvalidOperationException($"Room number '{number}' is already used.");
        }
    }

    // api/rooms: rooms without a special kind (offices, restaurants)
    public class RoomService : RoomTypeService<RoomModel, RoomRequestDto, RoomResponseDto>, IRoomService
    {
        private static readonly RoomCategory[] AllowedCategories = { RoomCategory.OfficeRoom };

        public RoomService(IDbContextService db, ILoggerService<RoomModel> logger) : base(db, logger) { }

        // Rooms table also holds bedrooms and halls; keep only plain rooms
        protected override IQueryable<RoomModel> Query() =>
            Db.Rooms.Where(r => EF.Property<string>(r, RoomConfiguration.Discriminator) == RoomKinds.Room);

        protected override void Validate(RoomRequestDto request)
        {
            if (!AllowedCategories.Contains(request.Category))
                throw new ArgumentException(request.Category switch
                {
                    RoomCategory.Bedroom => "Use api/bedrooms for bedrooms.",
                    RoomCategory.MeetingRoom => "Use api/meeting-halls for meeting rooms.",
                    RoomCategory.HallRoom => "Use api/party-halls for halls.",
                    RoomCategory.RestaurantRoom => "Use api/restaurants for restaurants.",
                    _ => $"Category must be one of: {string.Join(", ", AllowedCategories)}."
                });
        }

        protected override RoomResponseDto ToResponse(RoomModel model) => model.ToResponse();
        protected override void Apply(RoomRequestDto request, RoomModel model) => request.ApplyTo(model);
    }

    public class BedRoomService : RoomTypeService<BedRoomModel, BedRoomRequestDto, BedRoomResponseDto>, IBedRoomService
    {
        public BedRoomService(IDbContextService db, ILoggerService<BedRoomModel> logger) : base(db, logger) { }

        protected override BedRoomResponseDto ToResponse(BedRoomModel model) => model.ToResponse();
        protected override void Apply(BedRoomRequestDto request, BedRoomModel model) => request.ApplyTo(model);
    }

    public class MeetingHallService : RoomTypeService<MeetingHallModel, MeetingHallRequestDto, MeetingHallResponseDto>, IMeetingHallService
    {
        public MeetingHallService(IDbContextService db, ILoggerService<MeetingHallModel> logger) : base(db, logger) { }

        protected override MeetingHallResponseDto ToResponse(MeetingHallModel model) => model.ToResponse();
        protected override void Apply(MeetingHallRequestDto request, MeetingHallModel model) => request.ApplyTo(model);
    }

    public class PartyHallService : RoomTypeService<PartyHallModel, PartyHallRequestDto, PartyHallResponseDto>, IPartyHallService
    {
        public PartyHallService(IDbContextService db, ILoggerService<PartyHallModel> logger) : base(db, logger) { }

        protected override PartyHallResponseDto ToResponse(PartyHallModel model) => model.ToResponse();
        protected override void Apply(PartyHallRequestDto request, PartyHallModel model) => request.ApplyTo(model);
    }

    public class RestaurantService : RoomTypeService<RestaurantModel, RestaurantRequestDto, RestaurantResponseDto>, IRestaurantService
    {
        public RestaurantService(IDbContextService db, ILoggerService<RestaurantModel> logger) : base(db, logger) { }

        protected override void Validate(RestaurantRequestDto request)
        {
            if (request.OpensAt.HasValue != request.ClosesAt.HasValue)
                throw new ArgumentException("Give both OpensAt and ClosesAt, or neither (always open).");
            if (request.OpensAt is not null && request.OpensAt == request.ClosesAt)
                throw new ArgumentException("OpensAt and ClosesAt can't be the same time; leave both empty for always open.");
        }

        // Keep order history: a restaurant that has taken orders can only be deactivated
        protected override async Task EnsureCanDeleteAsync(int id, CancellationToken ct)
        {
            if (await Db.RestaurantOrders.AnyAsync(o => o.RestaurantId == id, ct))
                throw new InvalidOperationException("Restaurant has orders and can't be deleted. Set IsActive to false instead.");
        }

        protected override RestaurantResponseDto ToResponse(RestaurantModel model) => model.ToResponse();
        protected override void Apply(RestaurantRequestDto request, RestaurantModel model) => request.ApplyTo(model);
    }
}
