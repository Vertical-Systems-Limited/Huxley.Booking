using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.Excursions;
using Huxley.Itinerary.Domain.Extras;

namespace Huxley.Booking.Core.Itinerary.Excursions.Data;

public class ExcursionRecord
{
    public string ExcursionId { get; set; }
    public string FileNumber { get; set; }
    public string Description { get; set; }
    public string PayeeCompany { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string ExcursionName { get; set; }
    public string LocalAgent { get; set; }
    public string NoteText1 { get; set; }
    public string NoteText2 { get; set; }
    public string NoteText3 { get; set; }
    public string DeparturePoint { get; set; }
    public string ArrivalPoint { get; set; }
    public string StartDate { get; set; }
    public string StartTime { get; set; }
    public string EndDate { get; set; }
    public string EndTime { get; set; }
}

public static class ExcursionRecordExtensions
{
    /// <summary>
    /// The record's properties that are not columns of the excursion dataset the add and delete run files
    /// take. -ITINEXC.RUN reads them back, but dsTarscBookingExcursionItinerary has no such columns, so
    /// they are left out of anything written — the same set of columns the legacy CRM's typed dataset sends.
    /// </summary>
    public static readonly string[] NotInTarscSchema = ["NoteText1", "NoteText2", "NoteText3"];

    /// <summary>
    /// The extras on an itinerary, as TARSC's excursion lines.
    ///
    /// TARSC has no "extra" line of its own. An extra — a castle ticket, a show, something bought locally —
    /// is filed as an excursion, and the legacy CRM's export does exactly that: TarscExtraItineraryMapping
    /// writes each extra into dsTarscBookingExcursionItinerary, with the extra's description as the
    /// excursion's name and its date as the start date. Mirrored field for field, so a booking handed off
    /// from Huxley reads in TARSC the same as one exported from the CRM did.
    ///
    /// Built from the live Extra rather than the Domain's Excursion, which sits in Deprecating/.
    ///
    /// Cut to TARSC's column widths on the way out, as the hotel name is for accommodation: the itinerary
    /// is the source of truth for the wording, and a width is the accounts system's limit, not a reason to
    /// refuse the line.
    /// </summary>
    public static IEnumerable<ExcursionRecord> MapFromExtras(IEnumerable<Extra> extras, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var extra in extras)
        {
            yield return new ExcursionRecord
            {
                ExcursionId = rowNumber++.ToString(),
                FileNumber = fileNumber,
                PayeeCompany = extra.Supplier.TrimLength(57),
                PayeeCompanyReference = extra.Reference.TrimLength(44),
                ExcursionName = extra.Description.TrimLength(57),
                LocalAgent = "",

                // Blank rather than 0001-01-01 when the agent gave no date: TARSC reads a zero date as the
                // year zero, and an undated extra is better shown as undated than as two thousand years ago.
                StartDate = extra.Date == default ? "" : extra.Date.ToTarscDate()
            };
        }
    }

    public static IEnumerable<Excursion> ToDomainModels(this IEnumerable<ExcursionRecord> records)
    {
        return records.Select(r => r.ToDomain());
    }

    public static Excursion ToDomain(this ExcursionRecord record)
    {
        var domain = Excursion.Create(
            record.ExcursionName,
            record.DeparturePoint,
            record.StartDate.ParseDateTime(record.StartTime),
            record.ArrivalPoint,
            record.EndDate.ParseDateTime(record.EndTime)
        );
        
        domain.Description = record.Description;
        domain.LocalAgent = record.LocalAgent;
        domain.FileNumber = record.FileNumber;
        domain.PayeeCompany = record.PayeeCompany;
        domain.NotesText = $"{record.NoteText1} {record.NoteText2} {record.NoteText3}";
        domain.Reference = record.PayeeCompanyReference;

        return domain;
    }
}