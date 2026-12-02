using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.Ferries;
using Huxley.Itinerary.Domain.Ferries.Contracts;

namespace Huxley.Booking.Core.Itinerary.Ferries.Data;

public class FerryRecord
{
    public string FerryId { get; set; }
    public string FileNumber { get; set; }
    public string PayeeCompany { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string DepartPort { get; set; }
    public string DepartTerminal { get; set; }
    public string ArrivalPort { get; set; }
    public string ArrivalTerminal { get; set; }
    public string FerryCompany { get; set; }
    public string VehicleDescription { get; set; }
    public string VehicleRegistration { get; set; }
    public string VehicleLength { get; set; }
    public string DepartDate { get; set; }
    public string DepartTime { get; set; }
    public string CheckInTime { get; set; }
    public string ArrivalDate { get; set; }
    public string ArrivalTime { get; set; }
    public string Duration { get; set; }
    public string ReservationAllocation { get; set; }
    public string Remarks { get; set; }
}

public static class FerryRecordExtensions
{
    public static IEnumerable<Ferry> ToDomainModels(this IEnumerable<FerryRecord> records)
    {
        return records.Select(r => r.ToFerry());
    }

    public static Ferry ToFerry(this FerryRecord record)
    {
        return new FerryDto
        {
            Segments =
            [
                new FerryCrossingSegmentDto
                {
                    Operator = record.FerryCompany,
                    DeparturePoint = record.DepartPort,
                    DepartureDate = record.DepartDate.ParseDateTime(record.DepartTime),
                    Arrival = record.ArrivalPort,
                    ArrivalDate = record.ArrivalDate.ParseDateTime(record.ArrivalTime)
                }
            ],
            Supplier = record.PayeeCompany,
            Reference = record.PayeeCompanyReference,
            AgentNotes = record.Remarks
        }.ToDomain();
    }
}