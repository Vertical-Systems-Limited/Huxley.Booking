using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Itinerary.Domain.Flights;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Flights.Data;

public interface IFlightRepository
{
    Task<IEnumerable<Flight>> GetFlightsByFileNo(string fileNo);
    Task<bool> InsertFlights(IEnumerable<Flight> items, string fileNumber);

    /// <summary>Takes every flights line off the file, and says how many went.</summary>
    Task<int> DeleteFlights(string fileNumber);
}

public class FlightRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context ) : IFlightRepository
{
    public async Task<bool> InsertFlights(IEnumerable<Flight> items, string fileNumber)
    {
        var records = FlightRecordExtensions.MapFromDomain(items, fileNumber).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(
            dataSetName: "dsTarscBookingFlightItinerary",
            tableName: "dtFlightItinerary"
            ).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-AFLIITN.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting flights: " + result.Message);

        return true;
    }

    public async Task<IEnumerable<Flight>> GetFlightsByFileNo(string fileNo)
    {
        try
        {
            // get the flights from the runtime
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-ITINFLI.RUN",
                inputXml
            );
            
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching flight: " + result.Message);

            // deserialize the output xml
            var flightRecords = result.OutputXml.DeserializeXmlToEnumerableOf<FlightRecord>();
            
            // map to flights and return
            return flightRecords.ToFlights().ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get flights by file number {FileNo}", fileNo);
            throw;
        }
    }

    /// <summary>
    /// Takes every flights line off the booking's file. See <see cref="ItineraryLines"/> for why this
    /// reads before it deletes.
    /// </summary>
    public Task<int> DeleteFlights(string fileNumber) =>
        ItineraryLines.Delete<FlightRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-ITINFLI.RUN",
            deleteRunFile: "TARSCWS_V6\\-DFLIITN.RUN",
            dataSetName: "dsTarscBookingFlightItinerary",
            tableName: "dtFlightItinerary",
            fileNumber: fileNumber,
            describedAs: "flights");
}
