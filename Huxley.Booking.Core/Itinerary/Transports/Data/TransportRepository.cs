using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;
using Huxley.Itinerary.Domain.Transports;

namespace Huxley.Booking.Core.Itinerary.Transports.Data;

public interface ITransportRepository
{
    Task<IEnumerable<Transport>> GetTransportsForFileNo(string fileNo);
    Task<bool> InsertTransports(IEnumerable<Transport> items, string fileNumber);

    /// <summary>Takes every transport legs line off the file, and says how many went.</summary>
    Task<int> DeleteTransports(string fileNumber);
}

public class TransportRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : ITransportRepository
{
    public async Task<bool> InsertTransports(IEnumerable<Transport> items, string fileNumber)
    {
        var records = TransportRecordExtensions.MapFromDomain(items, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingTransportItinerary",
            tableName: "dtTransportItinerary"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-ATRPITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting crossings: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<Transport>> GetTransportsForFileNo(string fileNo)
    {
        try
        {
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINTRP.RUN",
                inputXml
            );
            
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching transports: " + result.Message);

            var transportRecords = result.OutputXml.DeserializeXmlToEnumerableOf<TransportRecord>();
            
            // Map legacy XML records to Central Domain
            return transportRecords.ToDomainModels().ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get transports by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every transport legs line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteTransports(string fileNumber) =>
        ItineraryLines.Delete<TransportRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINTRP.RUN",
            deleteRunFile: "TARSCWS_V6\\-DTRPITN.RUN",
            dataSetName: "dsTarscBookingTransportItinerary",
            tableName: "dtTransportItinerary",
            fileNumber: fileNumber,
            describedAs: "transport legs");
}
