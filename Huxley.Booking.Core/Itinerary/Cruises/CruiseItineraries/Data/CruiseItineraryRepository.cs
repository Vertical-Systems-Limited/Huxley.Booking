using System.Runtime.InteropServices.JavaScript;
using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Itinerary.Domain.Cruises;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Cruises.CruiseItineraries.Data;

public interface ICruiseItineraryRepository
{
    Task<IEnumerable<CruiseItineraryRecord>> GetCruiseItineraryRecordsForFileNo(string fileNo);
    Task<bool> InsertCruiseItineraries(IEnumerable<Cruise> cruises, string fileNumber);

    /// <summary>Takes every cruise itinerary line off the file, and says how many went.</summary>
    Task<int> DeleteCruiseItineraries(string fileNumber);

    /// <summary>Takes the file's empty legacy cruise lines off it, and says how many went.</summary>
    Task<int> DeleteEmptyLegacyCruiseItineraries(string fileNumber);
}

public class CruiseItineraryRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : ICruiseItineraryRepository
{
    public async Task<bool> InsertCruiseItineraries(IEnumerable<Cruise> cruises, string fileNumber)
    {
        var records = CruiseRecordExtensions.MapItineraryFromDomain(cruises, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingNewCruiseItinerary",
            tableName: "dtNewCruiseItinerary"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-ANCRITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting cruise itinerary: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<CruiseItineraryRecord>> GetCruiseItineraryRecordsForFileNo(string fileNo)
    {
        string StripMarkersFromTimeString(string timeString) =>
            timeString.Replace("T", "").Replace("Z", "").Trim();
        
        try
        {
             // get the cruise itinerary from the runtime
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINNCR.RUN",
                inputXml
            );
        
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching cruise itinerary: " + result.Message);

            // deserialize the output xml
            var cruiseItineraryRecords = result.OutputXml.DeserializeXmlToEnumerableOf<CruiseItineraryRecord>().ToList();
        
            // fix the time strings in the records
            foreach (var record in cruiseItineraryRecords)
            {
                record.DepartTime = StripMarkersFromTimeString(record.DepartTime);
                record.ArrivalTime = StripMarkersFromTimeString(record.ArrivalTime);
            }
            
            return cruiseItineraryRecords;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get cruise itinerary by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every cruise itinerary line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteCruiseItineraries(string fileNumber) =>
        ItineraryLines.Delete<CruiseItineraryRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINNCR.RUN",
            deleteRunFile: "TARSCWS_V6\\-DNCRITN.RUN",
            dataSetName: "dsTarscBookingNewCruiseItinerary",
            tableName: "dtNewCruiseItinerary",
            fileNumber: fileNumber,
            describedAs: "cruise itinerary");

    /// <summary>
    /// Takes off the file's legacy cruise lines that have nothing in them, which are left over from Booking's
    /// own saves. Until Booking sent each line's ship status, TARSC filed every port it was sent among the
    /// legacy lines, where VTARSC lists them empty. <see cref="DeleteCruiseItineraries"/> reads only the new
    /// list, so it never saw them, and every save added another set.
    ///
    /// Only an empty line goes (<see cref="LegacyCruiseItineraryRecord.HoldsNothing"/>). A legacy line someone
    /// typed into VTARSC is left alone.
    /// </summary>
    public Task<int> DeleteEmptyLegacyCruiseItineraries(string fileNumber) =>
        ItineraryLines.Delete<LegacyCruiseItineraryRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINCIT.RUN",
            deleteRunFile: "TARSCWS_V6\\-DCRUITN.RUN",
            dataSetName: "dsTarscBookingCruiseItinerary",
            tableName: "dtCruiseItinerary",
            fileNumber: fileNumber,
            describedAs: "legacy cruise",
            which: LegacyCruiseItineraryRecord.HoldsNothing);
}
