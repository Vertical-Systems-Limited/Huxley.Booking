using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;
using Huxley.Itinerary.Domain.Excursions;
using Huxley.Itinerary.Domain.Extras;

namespace Huxley.Booking.Core.Itinerary.Excursions.Data;

public interface IExcursionRepository
{
    Task<IEnumerable<Excursion>> GetExcursionsForFileNo(string fileNo);

    /// <summary>Writes an itinerary's extras onto the file as excursion lines — where TARSC files them.</summary>
    Task<bool> InsertExtras(IEnumerable<Extra> extras, string fileNumber);

    /// <summary>Takes every excursion line off the file, and says how many went.</summary>
    Task<int> DeleteExcursions(string fileNumber);
}

public class ExcursionRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : IExcursionRepository
{
    // The names the add and delete run files read the rows out of the XML by.
    private const string DataSetName = "dsTarscBookingExcursionItinerary";
    private const string TableName = "dtExcursionItinerary";

    public async Task<IEnumerable<Excursion>> GetExcursionsForFileNo(string fileNo)
    {
        try
        {
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINEXC.RUN",
                inputXml
            );

            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching excursions: " + result.Message);

            var excursionRecords = result.OutputXml.DeserializeXmlToEnumerableOf<ExcursionRecord>();

            // Map the legacy records to the central domain models
            return excursionRecords.ToDomainModels().ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get excursions by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Writes extras onto the file as excursions. See <see cref="ExcursionRecordExtensions.MapFromExtras"/>
    /// for why an extra becomes an excursion.
    ///
    /// This service only ever read excursions before, so none had ever been written from a Huxley
    /// itinerary: the editor's extras went nowhere at all.
    /// </summary>
    public async Task<bool> InsertExtras(IEnumerable<Extra> extras, string fileNumber)
    {
        var records = ExcursionRecordExtensions.MapFromExtras(extras, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: DataSetName,
            tableName: TableName,
            ignoreProperties: ExcursionRecordExtensions.NotInTarscSchema
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-AEXCITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting excursions: " + result.Message);

        return true;
    }

    /// <summary>
    /// Takes every excursion line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    ///
    /// Needed the moment extras started being written: a re-sync clears the file and adds the itinerary
    /// back, so anything added without also being cleared lands on the file once more with every edit.
    /// </summary>
    public Task<int> DeleteExcursions(string fileNumber) =>
        ItineraryLines.Delete<ExcursionRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINEXC.RUN",
            deleteRunFile: "TARSCWS_V6\\-DEXCITN.RUN",
            dataSetName: DataSetName,
            tableName: TableName,
            fileNumber: fileNumber,
            describedAs: "excursions",
            ignoreProperties: ExcursionRecordExtensions.NotInTarscSchema);
}
