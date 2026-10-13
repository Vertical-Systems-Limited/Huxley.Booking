using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Itinerary.Domain.Transfers;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Transfers.Data;

public interface ITransferRepository
{
    Task<IEnumerable<Transfer>> GetTransfersForFileNo(string fileNo);
    Task<bool> InsertTransfers(IEnumerable<Transfer> items, string fileNumber);

    /// <summary>Takes every transfers line off the file, and says how many went.</summary>
    Task<int> DeleteTransfers(string fileNumber);
}

public class TransferRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : ITransferRepository
{
    public async Task<bool> InsertTransfers(IEnumerable<Transfer> items, string fileNumber)
    {
        var records = TransferRecordExtensions.MapFromDomain(items, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingTransferItinerary",
            tableName: "dtTransferItinerary"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-ATRAITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting transfers: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<Transfer>> GetTransfersForFileNo(string fileNo)
    {
        try
        {
            // get the transfers from the runtime
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINTRA.RUN",
                inputXml
            );
            
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching transfers: " + result.Message);

            // deserialize the output xml
            var transferRecords = result.OutputXml.DeserializeXmlToEnumerableOf<TransferRecord>();
            
            // map to transfers and return
            return transferRecords.ToTransfers();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get transfers by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every transfers line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteTransfers(string fileNumber) =>
        ItineraryLines.Delete<TransferRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINTRA.RUN",
            deleteRunFile: "TARSCWS_V6\\-DTRAITN.RUN",
            dataSetName: "dsTarscBookingTransferItinerary",
            tableName: "dtTransferItinerary",
            fileNumber: fileNumber,
            describedAs: "transfers");
}
