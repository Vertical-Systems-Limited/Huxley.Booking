using Huxley.Booking.Core.Itinerary.Cruises.CruiseDetails.Data;
using Huxley.Booking.Core.Itinerary.Cruises.CruiseItineraries.Data;
using Huxley.Booking.Core.Helpers;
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
            if (!string.IsNullOrWhiteSpace(details.CabinCategory) || !string.IsNullOrWhiteSpace(details.CabinNumber) ||
                !string.IsNullOrWhiteSpace(details.DiningTime))
            {
                cabins.Add(new CruiseCabinDto
                {
                    CabinType = details.CabinCategory ?? "",
                    CabinNumber = details.CabinNumber ?? "",
                    DiningOption = details.DiningTime ?? ""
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

    public static IEnumerable<CruiseDetailsRecord> MapDetailsFromDomain(IEnumerable<Cruise> cruises, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var cruise in cruises)
        {
            // A cruise with no cabin still needs its details row, otherwise the ship, dates and
            // itinerary title never reach the booking.
            var cabins = cruise.Cabins.Count != 0
                ? cruise.Cabins.ToArray()
                : [null];

            foreach (var cabin in cabins)
            {
                yield return new CruiseDetailsRecord
                {
                    CruiseDetailsId = rowNumber++.ToString(),
                    FileNumber = fileNumber,
                    PayeeCompany = cruise.Supplier,
                    PayeeCompanyReference = cruise.Reference,
                    ShipName = cruise.ShipName,
                    ItineraryTitle = cruise.ItineraryName,
                    Duration = cruise.Duration.ToString(),
                    CabinCategory = cabin?.CabinType ?? "",
                    CabinNumber = cabin?.CabinNumber ?? "",
                    DeckName = "",
                    // The editor's dining option is free text; TARSC's DiningTime holds 11 characters.
                    DiningTime = (cabin?.DiningOption ?? "").Trim().TrimLength(11),
                    TableSize = "",
                    Services = "",
                    FareCode = "",
                    OnBoardCredit = "",
                    CreditAmount = "",
                    DepartDate = cruise.EmbarkationDate.ToTarscDate(),
                    CheckInTime = cruise.EmbarkationTime.ToTarscTime(),
                    SpecialRequests = cruise.EmbarkationNotes,
                    Remarks = cruise.DisembarkationNotes
                };
            }
        }
    }

    // A cruise line's ship status, as VTARSC's own form records it. TARSC lists a line as one of these two;
    // a line sent with neither lands among the file's legacy cruise lines, where VTARSC shows it empty and
    // the printed itinerary leaves it out.
    private const string InPort = "In Port";
    private const string AtSea = "At Sea";

    // TARSC holds a cruise line's port in 30 characters (dsTarscBookingNewCruiseItinerary, VTARSC's form).
    private const int TarscPortLength = 30;

    public static IEnumerable<CruiseItineraryRecord> MapItineraryFromDomain(IEnumerable<Cruise> cruises, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var cruise in cruises)
        {
            foreach (var port in cruise.Itinerary)
            {
                var atSea = IsAtSea(port);
                var date = port.Date.ToTarscDate();
                var portName = (port.Port ?? "").Trim();

                yield return new CruiseItineraryRecord
                {
                    CruiseId = rowNumber++.ToString(),
                    FileNumber = fileNumber,
                    ShipStatus = atSea ? AtSea : InPort,
                    // VTARSC names a sea day's port "At Sea"; one the agent renamed keeps its name.
                    ArrivalPort = (atSea && portName.Length == 0 ? AtSea : portName).TrimLength(TarscPortLength),
                    // A sea day keeps its date here too, not only as its cruising date: VTARSC's list shows
                    // a line's arrival date, and reading the file back orders the days by it.
                    ArrivalDate = date,
                    ArrivalTime = port.ArrivalTime.ToTarscTime(),
                    ArrivalDescription = "",
                    DepartDate = date,
                    DepartTime = port.DepartureTime.ToTarscTime(),
                    DepartDescription = "",
                    CruisingDate = atSea ? date : "",
                    CruisingTime = ""
                };
            }
        }
    }

    /// <summary>
    /// A day at sea: flagged as one by the cruise lookup, or a leg simply called "At Sea". The name counts
    /// too because a leg the agent adds by hand is never flagged, and a sea day read back from TARSC
    /// comes in as a leg named "At Sea".
    /// </summary>
    private static bool IsAtSea(CruiseItinerary port) =>
        port.IsAtSea || string.Equals((port.Port ?? "").Trim(), AtSea, StringComparison.OrdinalIgnoreCase);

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