using System.Data;
using Huxley.Booking.Core.Agents.Data;
using Huxley.Booking.Core.AnalysisCodes.Caching;
using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Booking.Core.Helpers;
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

    /// <summary>
    /// Records when a data protection question was last put to the customer. 1 is marketing, 2 is third
    /// party, matching the two flags on the booking.
    /// </summary>
    Task<bool> UpdateDpaDate(string fileNumber, int questionNumber, DateTime askedAt);

    /// <summary>Adds one note to the booking's List Amends. See <see cref="BookingRepository.AddAmendmentNote"/>.</summary>
    Task AddAmendmentNote(string fileNumber, string initials, string text);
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

    /// <summary>
    /// Records when a data protection question was last put to the customer.
    ///
    /// A call of its own per question, because that is what TARSC offers: -CREATEF takes the answers —
    /// DataProtectionFlag1 and 2 — but nothing on the booking write carries their dates, and -DPADATE
    /// sets one question at a time.
    ///
    /// Without it the answers reached TARSC with no date against them, so a consent taken this morning
    /// and one taken three years ago looked identical on the booking — which is the thing an audit asks
    /// about.
    /// </summary>
    public async Task<bool> UpdateDpaDate(string fileNumber, int questionNumber, DateTime askedAt)
    {
        try
        {
            var inputXml =
                $"<ROOT><BOOKING_REFERENCE>{fileNumber}</BOOKING_REFERENCE>" +
                $"<DPA_QUESTION_NUMBER>{questionNumber}</DPA_QUESTION_NUMBER>" +
                $"<DPA_DATE>{askedAt.ToTarscDate()}</DPA_DATE></ROOT>";

            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-DPADATE.RUN",
                inputXml
            );

            if (result.ErrorOccurred)
                throw new Exception($"Error occurred while setting DPA date {questionNumber}: " + result.Message);

            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed setting DPA date {QuestionNumber} on booking {FileNo}",
                questionNumber, fileNumber);
            throw;
        }
    }

    /// <summary>
    /// Adds one note to the booking's List Amends, through -AAMNLST.RUN — the run file the TARSC web service's
    /// fnAddBookingAmendmentList uses, with the dataset it takes.
    ///
    /// What the CRM handoff sends here is which quote, customer and brand the booking came from, which is
    /// how anyone in TARSC finds the CRM records behind a file. The CRM's own export always wrote that note.
    /// </summary>
    public async Task AddAmendmentNote(string fileNumber, string initials, string text)
    {
        var xml = new[] { AmendmentRecord.Note(fileNumber, initials, text, DateTime.Now) }
            .ToDataSet(dataSetName: "dsTarscBookingAmendmentList", tableName: "dtAmendment")
            .GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-AAMNLST.RUN",
            xml);

        if (result.ErrorOccurred)
            throw new Exception($"Error occurred while adding a List Amends note to booking {fileNumber}: " + result.Message);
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
}

internal class CreateBookingOutput
{
    public string FileNumber { get; set; }
}