using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;
using Huxley.Itinerary.Domain.CarHires; 

namespace Huxley.Booking.Core.Itinerary.CarHires.Data;

public interface ICarHireRepository
{
    Task<IEnumerable<CarHire>> GetCarHiresForFileNo(string fileNo);
    Task<bool> InsertCarHires(IEnumerable<CarHire> items, string fileNumber);

    /// <summary>Takes every car hire line off the file, and says how many went.</summary>
    Task<int> DeleteCarHires(string fileNumber);
}

public class CarHireRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : ICarHireRepository
{
    public async Task<bool> InsertCarHires(IEnumerable<CarHire> items, string fileNumber)
    {
        var records = CarHireRecordExtensions.MapFromDomain(items, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingCarHireItinerary",
            tableName: "dtCarHireItinerary"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-ACARITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting car hire: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<CarHire>> GetCarHiresForFileNo(string fileNo)
    {
        try
        {
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINCAR.RUN",
                inputXml
            );
            
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching car hires: " + result.Message);

            var carHireRecords = result.OutputXml.DeserializeXmlToEnumerableOf<CarHireRecord>();
            
            // Use the new mapping extension defined below
            return carHireRecords.ToDomainModels().ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get car hires by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every car hire line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteCarHires(string fileNumber) =>
        ItineraryLines.Delete<CarHireRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINCAR.RUN",
            deleteRunFile: "TARSCWS_V6\\-DCARITN.RUN",
            dataSetName: "dsTarscBookingCarHireItinerary",
            tableName: "dtCarHireItinerary",
            fileNumber: fileNumber,
            describedAs: "car hire");
}
