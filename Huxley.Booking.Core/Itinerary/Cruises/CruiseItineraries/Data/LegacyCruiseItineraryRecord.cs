namespace Huxley.Booking.Core.Itinerary.Cruises.CruiseItineraries.Data;

/// <summary>
/// One of a file's legacy cruise lines: VTARSC's "Cruise Itinerary Legacy Records", read with -ITINCIT and
/// deleted with -DCRUITN (dsTarscBookingCruiseItinerary). Booking never adds these. It only reads them, to take
/// off the empty ones (<see cref="HoldsNothing"/>).
///
/// The properties are the dataset's columns, in its order. Keep it that way: the delete sends every property
/// back as a column.
/// </summary>
public class LegacyCruiseItineraryRecord
{
    public string CruiseId { get; set; }
    public string FileNumber { get; set; }
    public string Reference { get; set; }
    public string Type { get; set; }
    public string DepartPort { get; set; }
    public string ArrivalPort { get; set; }
    public string DepartDate { get; set; }
    public string DepartTime { get; set; }
    public string ArrivalDate { get; set; }
    public string ArrivalTime { get; set; }
    public string Description { get; set; }
    public string LocalTourCompany { get; set; }

    /// <summary>
    /// A line with nothing in it: no reference, type, port, date, time, description or tour company.
    ///
    /// These are ours. Until Booking sent a cruise line's ship status, TARSC filed each port it was sent as one
    /// of these, and VTARSC lists them empty. A line someone typed into VTARSC always has something in it,
    /// so it never qualifies.
    ///
    /// TARSC hands back an empty time as midnight ("T00:00:00Z"), so a date or time made only of zeros and
    /// separators counts as empty.
    ///
    /// A static method, not a property: the delete sends every property of the record as a column.
    /// </summary>
    public static bool HoldsNothing(LegacyCruiseItineraryRecord line) =>
        Empty(line.Reference) && Empty(line.Type) &&
        Empty(line.DepartPort) && Empty(line.ArrivalPort) &&
        Empty(line.Description) && Empty(line.LocalTourCompany) &&
        NoDateOrTime(line.DepartDate) && NoDateOrTime(line.DepartTime) &&
        NoDateOrTime(line.ArrivalDate) && NoDateOrTime(line.ArrivalTime);

    private static bool Empty(string value) => string.IsNullOrWhiteSpace(value);

    private static bool NoDateOrTime(string value) =>
        Empty(value) || value.All(c => c == '0' || char.IsWhiteSpace(c) || "-/:.TZ".Contains(c));
}
