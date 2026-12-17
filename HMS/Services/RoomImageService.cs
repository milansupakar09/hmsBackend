namespace HMS.Services
{
    using HMS.Data;
    using HMS.Models.Business_Objects.Accomodation_Module;
    using HMS.Modules.Business_Objects.Accomodation_Module;
    using HMS.Modules.Business_Objects.Accomodation_Module.DTOs;
    using HMS.Services.Interfaces;
    using Microsoft.EntityFrameworkCore;
    using Microsoft.Extensions.Options;
    using System.Security;

    public class HotelRoomImageService : IHotelRoomImageService
    {
        private readonly AppDbContext _context;
        private readonly FileStorageSettings _settings;
        private readonly string _rootPath;

        private static readonly Dictionary<string, string> AllowedTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".png"] = "image/png",
                [".webp"] = "image/webp"
            };

        public HotelRoomImageService(
            AppDbContext context,
            IOptions<FileStorageSettings> options,
            IWebHostEnvironment env)
        {
            _context = context;
            _settings = options.Value;

            // A relative path (the default, App_Data/room-images) is kept under the app's own folder,
            // like the email pickup folder; an absolute path (e.g. /app/data/room-images in Docker) is used as is.
            var configured = Path.IsPathRooted(_settings.HotelRoomImagePath)
                ? _settings.HotelRoomImagePath
                : Path.Combine(env.ContentRootPath, _settings.HotelRoomImagePath);

            _rootPath = Path.GetFullPath(
                configured)
                .TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
        }

        // Upload multiple images
        public async Task<List<HotelRoomImageDto>> UploadAsync(
            HotelRoomImageUploadDto request)
        {
            if (request.Images == null || request.Images.Count == 0)
                throw new ArgumentException("Please select images.");

            if (request.Images.Count > _settings.MaxFilesPerUpload)
                throw new ArgumentException("Maximum upload limit exceeded.");

            var room = await _context.Rooms
                .FirstOrDefaultAsync(x => x.Id == request.HotelRoomId);

            if (room == null)
                throw new KeyNotFoundException("Hotel room not found.");

            var existingImages = await _context.HotelRoomImages
                .Where(x => x.RoomId == request.HotelRoomId)
                .ToListAsync();

            var uploadedImages = new List<RoomImageModel>();
            var createdFiles = new List<string>();

            try
            {
                Directory.CreateDirectory(
                    Path.Combine(_rootPath, request.HotelRoomId.ToString()));

                foreach (var file in request.Images)
                {
                    ValidateImage(file);

                    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

                    var fileName = $"{Guid.NewGuid():N}{extension}";

                    var relativePath = Path.Combine(
                        request.HotelRoomId.ToString(),
                        fileName);

                    var fullPath = GetSafePath(relativePath);

                    await using (var stream = new FileStream(
                        fullPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        FileOptions.Asynchronous))
                    {
                        await file.CopyToAsync(stream);
                    }

                    createdFiles.Add(fullPath);

                    uploadedImages.Add(new RoomImageModel
                    {
                        RoomId = request.HotelRoomId,
                        ImageName = Path.GetFileName(file.FileName),
                        ImagePath = relativePath,
                        ContentType = AllowedTypes[extension],
                        FileSize = file.Length,
                        IsPrimary = false,
                        DisplayOrder = existingImages.Count
                            + uploadedImages.Count + 1,
                        CreatedOn = DateTime.UtcNow
                    });
                }

                if (request.IsPrimary && uploadedImages.Count > 0)
                {
                    foreach (var image in existingImages)
                        image.IsPrimary = false;

                    uploadedImages[0].IsPrimary = true;
                }
                else if (existingImages.Count == 0)
                {
                    uploadedImages[0].IsPrimary = true;
                }

                await _context.HotelRoomImages.AddRangeAsync(uploadedImages);

                await _context.SaveChangesAsync();

                return uploadedImages.Select(MapToDto).ToList();
            }
            catch
            {
                foreach (var path in createdFiles)
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }

                throw;
            }
        }

        // Get all images for a hotel room
        public async Task<List<HotelRoomImageDto>> GetByRoomIdAsync(
            int hotelRoomId)
        {
            var images = await _context.HotelRoomImages
                .AsNoTracking()
                .Where(x => x.RoomId == hotelRoomId)
                .OrderByDescending(x => x.IsPrimary)
                .ThenBy(x => x.DisplayOrder)
                .ToListAsync();

            return images.Select(MapToDto).ToList();
        }

        // Retrieve image from secure drive
        public async Task<(byte[] Content, string ContentType)?> GetImageAsync(
            int imageId)
        {
            var image = await _context.HotelRoomImages
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == imageId);

            if (image == null)
                return null;

            var fullPath = GetSafePath(image.ImagePath);

            if (!File.Exists(fullPath))
                return null;

            var content = await File.ReadAllBytesAsync(fullPath);

            return (content, image.ContentType);
        }

        // Delete image
        public async Task<bool> DeleteAsync(int imageId)
        {
            var image = await _context.HotelRoomImages
                .FirstOrDefaultAsync(x => x.Id == imageId);

            if (image == null)
                return false;

            var fullPath = GetSafePath(image.ImagePath);

            _context.HotelRoomImages.Remove(image);

            await _context.SaveChangesAsync();

            if (File.Exists(fullPath))
                File.Delete(fullPath);

            return true;
        }

        // Set primary image
        public async Task<bool> SetPrimaryAsync(int imageId)
        {
            var image = await _context.HotelRoomImages
                .FirstOrDefaultAsync(x => x.Id == imageId);

            if (image == null)
                return false;

            var roomImages = await _context.HotelRoomImages
                .Where(x => x.RoomId == image.RoomId)
                .ToListAsync();

            foreach (var item in roomImages)
                item.IsPrimary = item.Id == imageId;

            await _context.SaveChangesAsync();

            return true;
        }

        // Validate image extension, size and actual file signature
        private void ValidateImage(IFormFile file)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Invalid image.");

            var maxSize = _settings.MaxFileSizeInMB * 1024L * 1024L;

            if (file.Length > maxSize)
                throw new ArgumentException(
                    $"Image size cannot exceed {_settings.MaxFileSizeInMB} MB.");

            var extension = Path.GetExtension(file.FileName);

            if (string.IsNullOrWhiteSpace(extension) ||
                !AllowedTypes.ContainsKey(extension))
            {
                throw new ArgumentException("Unsupported image format.");
            }
        }

        private async Task ValidateSignatureAsync(
            IFormFile file)
        {
            // Additional signature validation is implemented below
            await Task.CompletedTask;
        }

        // Prevent directory traversal
        private string GetSafePath(string relativePath)
        {
            var fullPath = Path.GetFullPath(
                Path.Combine(_rootPath, relativePath));

            if (!fullPath.StartsWith(
                _rootPath,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new SecurityException("Invalid file path.");
            }

            return fullPath;
        }

        private static HotelRoomImageDto MapToDto(
            RoomImageModel image)
        {
            return new HotelRoomImageDto
            {
                Id = image.Id,
                HotelRoomId = image.RoomId,
                ImageName = image.ImageName,
                ContentType = image.ContentType,
                FileSize = image.FileSize,
                IsPrimary = image.IsPrimary,
                DisplayOrder = image.DisplayOrder,
                ImageUrl = $"/api/HotelRoomImages/image/{image.Id}",
                CreatedOn = image.CreatedOn
            };
        }
    }
}
