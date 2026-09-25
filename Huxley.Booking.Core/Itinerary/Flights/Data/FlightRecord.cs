using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.Flights;
using Huxley.Itinerary.Domain.Flights.Contracts;

namespace Huxley.Booking.Core.Itinerary.Flights.Data;

public class FlightRecord
{
    public string FlightId { get; set; }
    public string FileNumber { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string PayeeCompany { get; set; }
    public string DepartAirport { get; set; }
    public string DepartTerminal { get; set; }
    public string ArrivalAirport { get; set; }
    public string ArrivalTerminal { get; set; }
    public string Class { get; set; }
    public string FlightNumber { get; set; }
    public string Airline { get; set; }
    public string DepartDate { get; set; }
    public string DepartTime { get; set; }
    public string CheckInTime { get; set; }
    public string ArrivalDate { get; set; }
    public string ArrivalTime { get; set; }
    public string Duration { get; set; }
    public string SeatAllocation { get; set; }
    public string SpecialRequests { get; set; }
    public string Remarks { get; set; }
    public string BaggageAllowance { get; set; }
}

public static class FlightRecordExtensions
{
    public static FlightSegmentDto ToFlightSegment(this FlightRecord record)
    {
        if (record == null)
            throw new ArgumentNullException(nameof(record));

        return new FlightSegmentDto
        {
            DeparturePointCode = record.DepartAirport ?? "",
            DeparturePointName = record.DepartAirport ?? "",
            DepartureTerminal = record.DepartTerminal ?? "",
            DepartureDateTime = ParseDateTime(record.DepartDate, record.DepartTime),
            ArrivalPointCode = record.ArrivalAirport ?? "",
            ArrivalPointName = record.ArrivalAirport ?? "",
            ArrivalTerminal = record.ArrivalTerminal ?? "",
            ArrivalDateTime = ParseDateTime(record.ArrivalDate, record.ArrivalTime),
            Carrier = record.Airline ?? "",
            CabinClass = record.Class ?? "",
            FlightNumber = record.FlightNumber ?? "",
            Baggage = record.BaggageAllowance ?? "",
            Seats = record.SeatAllocation ?? "",
            Meals = "",
            Extras = record.Remarks ?? "",
            SpecialRequests = record.SpecialRequests ?? ""
        };
    }

    public static IEnumerable<FlightRecord> MapFromDomain(IEnumerable<Flight> flights, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var flight in flights)
        {
            foreach (var segment in flight.Segments)
            {
                yield return new FlightRecord
                {
                    FlightId = rowNumber++.ToString(),
                    FileNumber = fileNumber,
                    PayeeCompany = flight.Supplier,
                    PayeeCompanyReference = flight.Reference,
                    DepartAirport = segment.DeparturePointCode,
                    DepartTerminal = segment.DepartureTerminal,
                    ArrivalAirport = segment.ArrivalPointCode,
                    ArrivalTerminal = segment.ArrivalTerminal,
                    Class = segment.CabinClass,
                    FlightNumber = segment.FlightNumber,
                    Airline = segment.Carrier,
                    DepartDate = segment.DepartureDateTime.ToTarscDate(),
                    DepartTime = segment.DepartureDateTime.ToTarscTime(),
                    CheckInTime = "",
                    ArrivalDate = segment.ArrivalDateTime.ToTarscDate(),
                    ArrivalTime = segment.ArrivalDateTime.ToTarscTime(),
                    Duration = "",
                    SeatAllocation = segment.Seats,
                    SpecialRequests = segment.SpecialRequests,
                    Remarks = segment.Extras,
                    BaggageAllowance = segment.Baggage
                };
            }
        }
    }

    public static IEnumerable<Flight> ToFlights(this IEnumerable<FlightRecord> records)
    {
        // Group records by FileNumber to handle multi-segment flights
        var flightGroups = records
            .GroupBy(r => r.FileNumber)
            .Select(group => group.OrderBy(r => ParseDateTime(r.DepartDate, r.DepartTime)).ToList());

        var flights = new List<Flight>();

        foreach (var group in flightGroups)
        {
            var segments = group.Select(r => r.ToFlightSegment()).ToArray();
            flights.Add(new FlightDto
            {
                Segments = segments,
                FlightType = segments.Length switch
                {
                    1 => FlightType.OneWay,
                    2 => FlightType.Return,
                    _ => FlightType.MultiLeg
                },
                Supplier = group.First().PayeeCompany,
                Reference = group.First().PayeeCompanyReference
            }.ToDomain());
        }

        return flights;
    }

    private static DateTime ParseDateTime(string date, string time)
    {
        var dateTimeString = $"{date} {time}".Trim();
        if (DateTime.TryParse(dateTimeString, out var result))
            return result;
        
        // Try just the date if time parsing fails
        if (DateTime.TryParse(date, out var dateOnly))
            return dateOnly;
            
        return DateTime.MinValue;
    }
}

// public static class FlightRecordExtensions
// {
//     public static Flight ToFlight(this FlightRecord flightRecord)
//     {
//         if (flightRecord == null)
//         {
//             throw new ArgumentNullException(nameof(flightRecord));
//         }
//
//         return new Flight
//         {
//             FlightId = flightRecord.FlightId,
//             FileNumber = flightRecord.FileNumber,
//             PayeeCompanyReference = flightRecord.PayeeCompanyReference,
//             PayeeCompany = flightRecord.PayeeCompany,
//             DepartAirport = flightRecord.DepartAirport,
//             DepartTerminal = flightRecord.DepartTerminal,
//             ArrivalAirport = flightRecord.ArrivalAirport,
//             ArrivalTerminal = flightRecord.ArrivalTerminal,
//             Class = flightRecord.Class,
//             FlightNumber = flightRecord.FlightNumber,
//             Airline = flightRecord.Airline,
//             DepartDate = flightRecord.DepartDate,
//             DepartTime = flightRecord.DepartTime,
//             CheckInTime = flightRecord.CheckInTime,
//             ArrivalDate = flightRecord.ArrivalDate,
//             ArrivalTime = flightRecord.ArrivalTime,
//             Duration = flightRecord.Duration,
//             SeatAllocation = flightRecord.SeatAllocation,
//             SpecialRequests = flightRecord.SpecialRequests,
//             Remarks = flightRecord.Remarks,
//             BaggageAllowance = flightRecord.BaggageAllowance
//         };
//     }
// }