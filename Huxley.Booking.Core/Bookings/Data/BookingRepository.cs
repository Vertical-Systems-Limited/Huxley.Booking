using System.Data;
using System.Security;
using Huxley.Booking.Core.Agents.Data;
using Huxley.Booking.Core.AnalysisCodes.Caching;
using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Hosting.Core.Data;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;
using IBranchRepository = Huxley.Booking.Core.Branches.Data.IBranchRepository;

namespace Huxley.Booking.Core.Bookings.Data;

public interface IBookingRepository
{
    Task<string> InsertBooking(CreateBookingDto booking);
    Task<BookingViewDto> GetBookingByFileNo(string fileNo);
    Task<bool> ConfirmBooking(string fileNumber);
    Task<FindFileBySupplierRefDto> GetFileNoBySupplierRef(string supplierCode, string supplierRef);
}

public class BookingRepository(
    ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context,
    IAnalysisCodeNameCache analysisCodeNameCache,
    IBranchRepository branchRepository,
    IAgentRepository agentRepository
    ) : IBookingRepository
{
    // supplier reference lookup paging
    private const int SupplierRefPageSize = 50;
    private const int SupplierRefMaxPages = 10;

    public async Task<string> InsertBooking(CreateBookingDto booking)
    {
        var record = BookingRecord.MapFromDto(booking);
        var xml = record.ToDataSet(dataSetName:"dsTarscBooking", tableName:"dtBooking").GetXml();
        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-CREATEF.RUN",
            xml
        );
        
        // check for errors
        if(result.ErrorOccurred)
            throw new Exception("Error occurred while inserting booking: " + result.Message);

        // unpack the new File Number from the output xml
        var createBookingOutput = result.OutputXml.DeserializeXmlToTypeOf<CreateBookingOutput>();
        
        // return the new File Number
        return createBookingOutput.FileNumber;
    }
    public async Task<BookingViewDto> GetBookingByFileNo(string fileNo)
    {
        try
        {
            // get the booking from the runtime
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-BOOKLTE.RUN",
                inputXml
            );
            
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching booking: " + result.Message);

            // deserialize the output xml
            var bookingRecord = result.OutputXml.DeserializeXmlToTypeOf<BookingRecordView>();

            // map to booking
            var booking = bookingRecord.ToBooking();
            
            // resolve agent name from the agent repository
            var agent = await agentRepository.GetAgent(booking.TarscInitials);
            booking.AgentName = agent.Name;
            
            // get the branch name from the branch repository
            var branch = await branchRepository.GetBranch(booking.BranchNumber);
            booking.BranchName = branch.BranchName;

            // resolve analysis code names from the per-tenant cache (falls back to null names on failure)
            try
            {
                var analysisCodes = await analysisCodeNameCache.GetSnapshot(context.Tenant.TenantId);
                booking.PrimaryCodeName = analysisCodes.TryGetName(AnalysisCodeType.Primary, booking.PrimaryCode);
                booking.SecondaryCodeName = analysisCodes.TryGetName(AnalysisCodeType.Secondary, booking.SecondaryCode);
                booking.TertiaryCodeName = analysisCodes.TryGetName(AnalysisCodeType.Tertiary, booking.TertiaryCode);
                booking.SubTertiaryCodeName = analysisCodes.TryGetName(AnalysisCodeType.SubTertiary, booking.SubTertiaryCode, booking.TertiaryCode);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed to resolve analysis code names for file number {FileNo}", fileNo);
            }

            return booking;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get booking by file number {FileNo}", fileNo);
            throw;
        }
    }

    public async Task<bool> ConfirmBooking(string fileNumber)
    {
        try
        {
            // confirm the booking in the runtime
            var inputXml = $"<ROOT><FILENO>{fileNumber}</FILENO></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-AUTOCONF.RUN",
                inputXml
            );
            
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while confirming booking: " + result.Message);

            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to confirm booking by file number {FileNo}", fileNumber);
            throw;
        }
    }
    
    public async Task<FindFileBySupplierRefDto> GetFileNoBySupplierRef(string supplierCode, string supplierRef)
    {
        // trim once so the runtime query and the match below use the same values
        supplierCode = (supplierCode ?? string.Empty).Trim();
        supplierRef = (supplierRef ?? string.Empty).Trim();

        try
        {
            // the runtime searches by reference only (across all suppliers), so the supplier
            // code is matched here - walk the pages until we find it or run out of results.
            // paging mirrors the legacy web app (TransactionSearchResultsList): IDENTIFIER is a
            // cursor - empty for the first page, then the Temp value of the previous page's last
            // row. PAGE_NUMBER starts at 0 and counts pages already read.
            // the legacy web app uppercases every value it sends ("to stay consistent with old TARSC"),
            // so do the same for the reference and the cursor
            var runtimeRef = supplierRef.ToUpperInvariant();
            var identifier = string.Empty;
            for (var pageNumber = 0; pageNumber < SupplierRefMaxPages; pageNumber++)
            {
                // escape the free-text values - they may contain & or <
                var inputXml = "<ROOT>" +
                               $"<REFERENCE_PNR>{SecurityElement.Escape(runtimeRef)}</REFERENCE_PNR>" +
                               $"<PAGE_SIZE>{SupplierRefPageSize}</PAGE_SIZE>" +
                               $"<PAGE_NUMBER>{pageNumber}</PAGE_NUMBER>" +
                               $"<IDENTIFIER>{SecurityElement.Escape(identifier)}</IDENTIFIER>" +
                               "</ROOT>";
                var result = await client.ExecuteRunFile(
                    context.Tenant.TarscServerAddress,
                    context.Tenant.TarscServerPort,
                    "TARSCWS_V6\\-REFPNR.RUN",
                    inputXml
                );

                // check for errors
                if(result.ErrorOccurred)
                    throw new Exception("Error occurred while looking up reference/pnr: " + result.Message);

                // deserialize the output xml
                var page = result.OutputXml.DeserializeXmlToEnumerableOf<SupplierRefLookupOutput>().ToList();

                // code/ref pairs are unique, so the first match is the booking
                // runtime fields can come back padded or in a different case, so compare loosely
                var lookupResult = page.FirstOrDefault(x =>
                    string.Equals(x.Company?.Trim(), supplierCode, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(x.Reference?.Trim(), supplierRef, StringComparison.OrdinalIgnoreCase));
                if(lookupResult != null)
                    return FindFileBySupplierRefDto.CreateFound(lookupResult.FileNumber);

                // a short page means there are no more results
                if(page.Count < SupplierRefPageSize)
                    break;

                // move the cursor on to the last row of this page
                var nextIdentifier = page[^1].Temp?.Trim().ToUpperInvariant() ?? string.Empty;

                // if the cursor didn't move, the runtime isn't paging - stop rather than re-read the same rows
                if(nextIdentifier.Length == 0 || nextIdentifier == identifier)
                {
                    logger.LogWarning("Supplier reference {SupplierRef} paging cursor did not advance after page {PageNumber}; stopped searching", supplierRef, pageNumber);
                    break;
                }
                identifier = nextIdentifier;

                if(pageNumber == SupplierRefMaxPages - 1)
                    logger.LogWarning("Supplier reference {SupplierRef} still had results after {MaxPages} pages; stopped searching", supplierRef, SupplierRefMaxPages);
            }

            // nothing found is a valid outcome, not an error
            logger.LogInformation("No booking found for supplier {SupplierCode} reference {SupplierRef}", supplierCode, supplierRef);
            return FindFileBySupplierRefDto.CreateNotFound();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get booking by supplier reference {SupplierRef}", supplierRef);
            throw;
        }
    }
}

internal class CreateBookingOutput
{
    public string FileNumber { get; set; }
}

internal class SupplierRefLookupOutput
{
    public string FileNumber { get; set; }
    public string Company {get; set; }
    public string Reference {get; set; }
    // paging cursor - passed back to the runtime as IDENTIFIER to fetch the next page
    public string Temp {get; set; }
}