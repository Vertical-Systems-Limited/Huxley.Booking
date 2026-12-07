using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.Rails;
using Huxley.Itinerary.Domain.Rails.Contracts;

namespace Huxley.Booking.Core.Itinerary.Rails.Data;

public class RailRecord
{
    public string RailId { get; set; }
    public string FileNumber { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string PayeeCompany { get; set; }
    public string DepartPoint { get; set; }
    public string ArrivalPoint { get; set; }
    public string Class { get; set; }
    public string TrainNumber { get; set; }
    public string Company { get; set; }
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

public static class RailRecordExtensions
{
    public static IEnumerable<Rail> ToDomainModels(this IEnumerable<RailRecord> records)
    {
        return records.Select(r => r.ToRail());
    }

    public static IEnumerable<RailRecord> MapFromDomain(IEnumerable<Rail> rails, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var rail in rails)
        {
            foreach (var segment in rail.Segments)
            {
                yield return new RailRecord
                {
                    RailId = rowNumber++.ToString(),
                    FileNumber = fileNumber,
                    PayeeCompany = rail.Supplier,
                    PayeeCompanyReference = rail.Reference,
                    DepartPoint = segment.DepartureStation,
                    ArrivalPoint = segment.ArrivalStation,
                    Class = segment.CarriageClass,
                    TrainNumber = segment.TrainNo,
                    Company = "",
                    DepartDate = DatePartOf(segment.DepartureDate),
                    DepartTime = TimePartOf(segment.DepartureDate),
                    CheckInTime = "",
                    ArrivalDate = DatePartOf(segment.ArrivalDate),
                    ArrivalTime = TimePartOf(segment.ArrivalDate),
                    Duration = "",
                    SeatAllocation = segment.ReservedSeats,
                    // The customer's notes go in the special requests, where the CRM's export always put a rail's
                    // notes. Not the agent's anywhere: TARSC prints a rail's remarks on the customer's documents
                    // (Faye's #234), and the customer's notes in both would print twice.
                    SpecialRequests = rail.CustomerNotes.ToTarscRemark(),
                    Remarks = "",
                    BaggageAllowance = ""
                };
            }
        }
    }

    // A rail segment holds its departure and arrival as single strings carrying both date and time,
    // which is how the read side combines them. TARSC wants them apart again.
    private static string DatePartOf(string dateAndTime) =>
        DateTime.TryParse(dateAndTime, out var parsed)
            ? parsed.ToTarscDate()
            : (dateAndTime ?? "").Split(' ')[0];

    private static string TimePartOf(string dateAndTime)
    {
        if (DateTime.TryParse(dateAndTime, out var parsed))
            return parsed.ToTarscTime();

        var parts = (dateAndTime ?? "").Split(' ');
        return parts.Length > 1 ? parts[1] : "";
    }

    public static Rail ToRail(this RailRecord record)
    {
        return new RailDto
        {
            Segments =
            [
                new RailSegmentDto
                {
                    DepartureStation = record.DepartPoint,
                    DepartureDate = $"{record.DepartDate} {record.DepartTime}".Trim(),
                    ArrivalStation = record.ArrivalPoint,
                    ArrivalDate = $"{record.ArrivalDate} {record.ArrivalTime}".Trim(),
                    TrainNo = record.TrainNumber,
                    CarriageClass = record.Class,
                    ReservedSeats = record.SeatAllocation
                }
            ],
            Supplier = record.PayeeCompany,
            Reference = record.PayeeCompanyReference,
            AgentNotes = record.Remarks,
            CustomerNotes = record.SpecialRequests
        }.ToDomain();
    }
}