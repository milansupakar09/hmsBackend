namespace HMS.Controllers
{
    using HMS.Modules.Business_Objects.Accomodation_Module.DTOs;
    using HMS.Modules.Security_Objects;
    using HMS.Services.Interfaces;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class HotelRoomImagesController : ControllerBase
    {
        private readonly IHotelRoomImageService _imageService;

        public HotelRoomImagesController(
            IHotelRoomImageService imageService)
        {
            _imageService = imageService;
        }

        // Upload multiple images
        [HttpPost("upload")]
        [HasPermission(Permissions.RoomImages.Manage)]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(55 * 1024 * 1024)]
        public async Task<IActionResult> Upload(
            [FromForm] HotelRoomImageUploadDto request)
        {
            try
            {
                var result = await _imageService.UploadAsync(request);

                return Ok(new
                {
                    Success = true,
                    Message = "Images uploaded successfully.",
                    Data = result
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        // Get all images by room ID
        [HttpGet("room/{hotelRoomId:int}")]
        [HasPermission(Permissions.RoomImages.View)]
        public async Task<IActionResult> GetByRoomId(int hotelRoomId)
        {
            var result = await _imageService.GetByRoomIdAsync(hotelRoomId);

            return Ok(result);
        }

        // Get individual image
        [HttpGet("image/{imageId:int}")]
        [HasPermission(Permissions.RoomImages.View)]
        public async Task<IActionResult> GetImage(int imageId)
        {
            var result = await _imageService.GetImageAsync(imageId);

            if (result == null)
                return NotFound("Image not found.");

            return File(
                result.Value.Content,
                result.Value.ContentType);
        }

        // Delete image
        [HttpDelete("{imageId:int}")]
        [HasPermission(Permissions.RoomImages.Manage)]
        public async Task<IActionResult> Delete(int imageId)
        {
            var result = await _imageService.DeleteAsync(imageId);

            if (!result)
                return NotFound("Image not found.");

            return Ok(new
            {
                Success = true,
                Message = "Image deleted successfully."
            });
        }

        // Set primary image
        [HttpPut("{imageId:int}/primary")]
        [HasPermission(Permissions.RoomImages.Manage)]
        public async Task<IActionResult> SetPrimary(int imageId)
        {
            var result = await _imageService.SetPrimaryAsync(imageId);

            if (!result)
                return NotFound("Image not found.");

            return Ok(new
            {
                Success = true,
                Message = "Primary image updated successfully."
            });
        }
    }
}
