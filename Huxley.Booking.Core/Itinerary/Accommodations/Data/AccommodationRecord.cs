using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.Accommodations;
using Huxley.Itinerary.Domain.Accommodations.Contracts;

namespace Huxley.Booking.Core.Itinerary.Accommodations.Data;

public class AccommodationRecord
{
    public string AccommodationId { get; set; }
    public string FileNumber { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string PayeeCompany { get; set; }
    public string HotelName { get; set; }
    public string RoomType { get; set; }
    public string BoardBasis { get; set; }
    public string CheckInDate { get; set; }
    public string CheckInTime { get; set; }
    public string CheckOutDate { get; set; }
    public string CheckOutTime { get; set; }
    public string Nights { get; set; }
    public string SpecialRequests { get; set; }
    public string Remarks { get; set; }
    public string AccommodationType { get; set; }
}

public static class AccommodationRecordExtensions
{
    public static IEnumerable<Accommodation> ToAccommodations(this IEnumerable<AccommodationRecord> records)
    {
        var accommodationGroups = records
            .GroupBy(r => new { r.FileNumber, r.HotelName, r.CheckInDate });

        foreach (var group in accommodationGroups)
        {
            var firstRecord = group.First();
            
            yield return new AccommodationDto
            {
                Name = firstRecord.HotelName ?? "",
                Resort = "",
                CheckInDate = ParseDate(firstRecord.CheckInDate),
                CheckOutDate = ParseDate(firstRecord.CheckOutDate),
                Nights = int.TryParse(firstRecord.Nights, out var n) ? n : 0,
                Supplier = firstRecord.PayeeCompany,
                Reference = firstRecord.PayeeCompanyReference,
                Rooms = group.Select(record => new AccommodationRoomDto
                {
                    RoomType = record.RoomType ?? "",
                    Board = record.BoardBasis ?? "",
                    Price = 0,
                    SpecialRequests = record.SpecialRequests ?? ""
                }).ToArray(),
                // ToDomain() maps Taxes with .Select(), so null throws and the whole itinerary fails (B3).
                Taxes = []
            }.ToDomain();
        }
    }

    /// <summary>The check-in time a hotel goes to TARSC with when the itinerary gives none.</summary>
    public static readonly TimeOnly DefaultCheckInTime = new(16, 0);

    public static IEnumerable<AccommodationRecord> MapFromDomain(
        IEnumerable<Accommodation> accommodations, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var accommodation in accommodations)
        {
            foreach (var room in accommodation.Rooms)
            {
                yield return new AccommodationRecord
                {
                    AccommodationId = rowNumber++.ToString(),
                    FileNumber = fileNumber,
                    PayeeCompany = accommodation.Supplier,
                    PayeeCompanyReference = accommodation.Reference,
                    HotelName = accommodation.Name.TrimLength(65),
                    RoomType = room.RoomType,
                    BoardBasis = room.Board.TrimLength(44),
                    CheckInDate = accommodation.CheckInDate.ToTarscDate(),
                    // TARSC's documents put the day's lines in time order, so a hotel with no time sorted ahead
                    // of the flight that gets the customer there (Faye's #170). 16:00 when none was given.
                    CheckInTime = (accommodation.CheckInTime ?? DefaultCheckInTime).ToTarscTime(),
                    CheckOutDate = accommodation.CheckOutDate.ToTarscDate(),
                    CheckOutTime = accommodation.CheckOutTime.ToTarscTime(),
                    Nights = accommodation.Nights.ToString(),
                    SpecialRequests = room.SpecialRequests,
                    // The customer's notes, never the agent's: TARSC prints a line's remarks on the customer's
                    // documents (the DC6, DCX and the itinerary), and the editor tells the agent the customer never
                    // sees their notes (Faye's #234). TARSC has nowhere for notes that don't print.
                    Remarks = accommodation.CustomerNotes.ToTarscRemark(),
                    AccommodationType = ""
                };
            }
        }
    }


    private static DateOnly ParseDate(string dateString)
    {
        if (DateTime.TryParse(dateString, out var result))
        {
            return DateOnly.FromDateTime(result);
        }
        return DateOnly.FromDateTime(DateTime.MinValue);
    }
}