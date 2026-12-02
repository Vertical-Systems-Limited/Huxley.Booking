using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Itinerary.Domain.ExtraNotes;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.ExtraNotes.Data;

public interface IExtraNoteRepository
{
    Task<IEnumerable<ExtraNote>> GetExtraNotesForFileNo(string fileNo);
    Task<bool> InsertExtraNotes(IEnumerable<ExtraNote> items, string fileNumber);

    /// <summary>Takes every extra notes line off the file, and says how many went.</summary>
    Task<int> DeleteExtraNotes(string fileNumber);
}

public class ExtraNoteRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : IExtraNoteRepository
{
    public async Task<bool> InsertExtraNotes(IEnumerable<ExtraNote> items, string fileNumber)
    {
        var records = ExtraNoteRecordExtensions.MapFromDomain(items, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingExtraNotesItinerary",
            tableName: "dtExtraNotesItinerary"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-AEXTITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting extra notes: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<ExtraNote>> GetExtraNotesForFileNo(string fileNo)
    {
        try
        {
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINEXT.RUN",
                inputXml
            );
        
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching Extra Notes: " + result.Message);

            var extraNotesRecords = result.OutputXml.DeserializeXmlToEnumerableOf<ExtraNoteRecord>();
        
            // Use the new mapping extension
            return extraNotesRecords.ToDomainModels().ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get Extra Notes by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every extra notes line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteExtraNotes(string fileNumber) =>
        ItineraryLines.Delete<ExtraNoteRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINEXT.RUN",
            deleteRunFile: "TARSCWS_V6\\-DEXTITN.RUN",
            dataSetName: "dsTarscBookingExtraNotesItinerary",
            tableName: "dtExtraNotesItinerary",
            fileNumber: fileNumber,
            describedAs: "extra notes");
}
