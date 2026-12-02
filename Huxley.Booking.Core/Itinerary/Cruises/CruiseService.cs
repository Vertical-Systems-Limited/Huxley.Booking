using Huxley.Booking.Core.Itinerary.Cruises.CruiseDetails.Data;
using Huxley.Booking.Core.Itinerary.Cruises.CruiseItineraries.Data;
using Huxley.Itinerary.Domain.Cruises;

namespace Huxley.Booking.Core.Itinerary.Cruises;

public interface ICruiseService
{
    Task<IEnumerable<Cruise>> GetCruisesForFileNo(string fileNo);
    Task<bool> InsertCruises(IEnumerable<Cruise> cruises, string fileNumber);
}

public class CruiseService(
    ICruiseDetailsRepository cruiseDetailsRepository,
    ICruiseItineraryRepository cruiseItineraryRepository
    ) : ICruiseService
{
    /// <summary>
    /// A cruise is two records in TARSC — its details and its port-by-port itinerary — so both runfiles
    /// are written. Sequentially, not in parallel: the details row is what the itinerary hangs off.
    /// </summary>
    public async Task<bool> InsertCruises(IEnumerable<Cruise> cruises, string fileNumber)
    {
        var list = cruises.ToList();
        if (list.Count == 0)
            return true;

        await cruiseDetailsRepository.InsertCruiseDetails(list, fileNumber);
        await cruiseItineraryRepository.InsertCruiseItineraries(list, fileNumber);

        return true;
    }

    public async Task<IEnumerable<Cruise>> GetCruisesForFileNo(string fileNo)
    {
        // Fetch both details and itineraries in parallel
        var detailsTask = cruiseDetailsRepository.GetCruiseDetailsRecordsForFileNo(fileNo);
        var itinerariesTask = cruiseItineraryRepository.GetCruiseItineraryRecordsForFileNo(fileNo);

        await Task.WhenAll(detailsTask, itinerariesTask);

        var detailsRecords = detailsTask.Result;
        var itineraryRecords = itinerariesTask.Result;

        // Use the extension method to combine and map to domain models
        return detailsRecords.ToCruises(itineraryRecords);
    }
}