using HMS.Modules.Transaction_Objects.DTOs;

namespace HMS.Services
{
    // Errors: ArgumentException -> 400 (bad period / section)
    public interface IGstReturnService
    {
        Task<GstReturnSummaryDto> GetSummaryAsync(GstReturnQuery query, CancellationToken ct = default);

        // One GSTR-1 section as CSV, with the GSTN offline tool's column headings.
        // section: b2b, b2cs, cdnr, hsn-b2b, hsn-b2c, docs
        Task<(string FileName, string Csv)> GetCsvAsync(string section, GstReturnQuery query, CancellationToken ct = default);

        static readonly string[] Sections = { "b2b", "b2cs", "cdnr", "hsn-b2b", "hsn-b2c", "docs" };
    }
}
