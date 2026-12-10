using System.Text;
using HMS.Modules.Security_Objects;
using HMS.Modules.Transaction_Objects.DTOs;
using HMS.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HMS.Controllers
{
    [ApiController]
    [Route("api/gst/returns")]
    [Authorize]
    [HasPermission(Permissions.Reports.Gst)]
    public class GstReturnsController : ControllerBase
    {
        private readonly IGstReturnService _returns;

        public GstReturnsController(IGstReturnService returns)
        {
            _returns = returns;
        }

        // GET api/gst/returns?month=2026-12            (or ?from=2026-10-01&to=2026-12-31)
        // GSTR-1 tables (B2B, B2CS, CDNR, HSN, documents) + GSTR-3B 3.1(a) + a reconciliation check
        [HttpGet]
        public async Task<ActionResult<GstReturnSummaryDto>> Summary([FromQuery] GstReturnQuery query, CancellationToken ct)
        {
            try
            {
                return Ok(await _returns.GetSummaryAsync(query, ct));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        // GET api/gst/returns/csv/b2b?month=2026-12
        // Sections: b2b, b2cs, cdnr, hsn-b2b, hsn-b2c, docs (column headings of the GSTN offline tool)
        [HttpGet("csv/{section}")]
        public async Task<IActionResult> Csv(string section, [FromQuery] GstReturnQuery query, CancellationToken ct)
        {
            try
            {
                var (fileName, csv) = await _returns.GetCsvAsync(section, query, ct);
                // UTF-8 with BOM so Excel shows names correctly
                var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
                return File(bytes, "text/csv", fileName);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }
    }
}
