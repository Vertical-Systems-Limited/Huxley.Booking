using Huxley.Booking.Core.Helpers;

namespace Huxley.Booking.Core.Bookings.Data;

/// <summary>
/// One line of a booking's List Amends, as TARSC's dsTarscBookingAmendmentList takes it through -AAMNLST.RUN.
///
/// Only the columns the CRM's export fills (Intuiti.CRM.Core's TarscAmendmentMapping); the dataset's Duration,
/// RunFile and OldCost are left out, as a typed dataset leaves an unset column out of its XML.
/// </summary>
public class AmendmentRecord
{
    public string FileNumber { get; set; }
    public string AmendmentDate { get; set; }
    public string AmendmentTime { get; set; }
    public string Initials { get; set; }
    public string AmendmentType { get; set; }
    public string AmendmentText { get; set; }

    /// <summary>
    /// A note as the CRM writes one: type "N", dated now, initialled by the agent, cut to the 72 characters
    /// TARSC holds and the 3 its initials hold.
    ///
    /// The time is 24-hour. The CRM's export formats it "hh:mm:ss", which is 12-hour with no AM/PM, so an
    /// afternoon handoff is recorded as the morning — not something worth copying.
    /// </summary>
    public static AmendmentRecord Note(string fileNumber, string initials, string text, DateTime at) => new()
    {
        FileNumber = fileNumber,
        AmendmentDate = at.ToTarscDate(),
        AmendmentTime = at.ToString("HH:mm:ss"),
        Initials = (initials ?? "").TrimLength(3),
        AmendmentType = "N",
        AmendmentText = (text ?? "").Trim().TrimLength(72)
    };
}
