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