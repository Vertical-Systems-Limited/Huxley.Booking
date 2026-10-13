using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Itinerary.Domain.Cruises;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Cruises.CruiseDetails.Data;


public interface ICruiseDetailsRepository
{
    Task<IEnumerable<CruiseDetailsRecord>> GetCruiseDetailsRecordsForFileNo(string fileNo);   
    Task<bool> InsertCruiseDetails(IEnumerable<Cruise> cruises, string fileNumber);

    /// <summary>Takes every cruise details line off the file, and says how many went.</summary>
    Task<int> DeleteCruiseDetails(string fileNumber);
}

public class CruiseDetailsRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : ICruiseDetailsRepository
{
    public async Task<bool> InsertCruiseDetails(IEnumerable<Cruise> cruises, string fileNumber)
    {
        var records = CruiseRecordExtensions.MapDetailsFromDomain(cruises, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingCruiseDetails",
            tableName: "dtCruiseDetails"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-ACRDITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting cruise details: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<CruiseDetailsRecord>> GetCruiseDetailsRecordsForFileNo(string fileNo)
    {
        try
        {
            // get the cruise details from the runtime
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINCFO.RUN",
                inputXml
            );
        
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching cruise details: " + result.Message);

            // deserialize the output xml
            var cruiseDetailsRecords = result.OutputXml.DeserializeXmlToEnumerableOf<CruiseDetailsRecord>();
        
            return cruiseDetailsRecords.ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get cruise details by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every cruise details line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteCruiseDetails(string fileNumber) =>
        ItineraryLines.Delete<CruiseDetailsRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINCFO.RUN",
            deleteRunFile: "TARSCWS_V6\\-DCRDITN.RUN",
            dataSetName: "dsTarscBookingCruiseDetails",
            tableName: "dtCruiseDetails",
            fileNumber: fileNumber,
            describedAs: "cruise details");
}
