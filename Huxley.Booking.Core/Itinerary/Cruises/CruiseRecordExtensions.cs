using Huxley.Booking.Core.Itinerary.Cruises.CruiseDetails.Data;
using Huxley.Booking.Core.Itinerary.Cruises.CruiseItineraries.Data;
using Huxley.Itinerary.Domain.Cruises;
using Huxley.Itinerary.Domain.Cruises.Contracts;

namespace Huxley.Booking.Core.Itinerary.Cruises;

public static class CruiseRecordExtensions
{
    public static IEnumerable<Cruise> ToCruises(
        this IEnumerable<CruiseDetailsRecord> detailsRecords,
        IEnumerable<CruiseItineraryRecord> itineraryRecords)
    {
        var cruises = new List<Cruise>();

        foreach (var details in detailsRecords)
        {
            var cabins = new List<CruiseCabinDto>();
            if (!string.IsNullOrWhiteSpace(details.CabinCategory) || !string.IsNullOrWhiteSpace(details.CabinNumber))
            {
                cabins.Add(new CruiseCabinDto
                {
                    CabinType = details.CabinCategory ?? "",
                    CabinNumber = details.CabinNumber ?? ""
                });
            }

            var matchingItineraries = itineraryRecords
                .Where(i => i.FileNumber == details.FileNumber)
                .OrderBy(i => ParseDateOnly(i.ArrivalDate));

            var day = 1;
            var itinerary = matchingItineraries.Select(itinRecord => new CruiseItineraryDto
            {
                Day = day++,
                Port = itinRecord.ArrivalPort ?? "At Sea",
                ArrivalTime = ParseTimeOnly(itinRecord.ArrivalTime),
                DepartureTime = ParseTimeOnly(itinRecord.DepartTime),
                Date = ParseDateOnly(itinRecord.ArrivalDate)
            }).ToArray();

            cruises.Add(new CruiseDto
            {
                ShipName = details.ShipName ?? "",
                ItineraryName = details.ItineraryTitle ?? "",
                Duration = int.TryParse(details.Duration, out var dur) ? dur : 0,
                EmbarkationDate = ParseDateOnly(details.DepartDate),
                EmbarkationNotes = details.SpecialRequests,
                DisembarkationNotes = details.Remarks,
                Supplier = details.PayeeCompany,
                Reference = details.PayeeCompanyReference,
                Cabins = cabins.ToArray(),
                Itinerary = itinerary
            }.ToDomain());
        }

        return cruises;
    }

    private static DateOnly ParseDateOnly(string date)
    {
        if (DateOnly.TryParse(date, out var result))
            return result;
        return DateOnly.MinValue;
    }

    private static TimeOnly? ParseTimeOnly(string time)
    {
        if (string.IsNullOrWhiteSpace(time))
            return null;
            
        if (TimeOnly.TryParse(time, out var result))
            return result;
        return null;
    }
}