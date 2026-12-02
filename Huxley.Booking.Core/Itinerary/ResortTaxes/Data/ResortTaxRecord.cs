using System.Globalization;
using Huxley.Itinerary.Domain.Taxes;

namespace Huxley.Booking.Core.Itinerary.ResortTaxes.Data;

/// <summary>
/// A resort tax as TARSC holds one — <c>dtResortTax</c> in <c>dsTarscBookingResortTax</c>.
///
/// Every column is a string because that is what the run files read. The dataset is serialised to XML and
/// the run file parses it, so a decimal written with a comma for a decimal point would be read as a
/// different number; everything here is formatted invariantly for that reason.
/// </summary>
public class ResortTaxRecord
{
    public string FileNumber { get; set; } = "";

    /// <summary>Where the tax sits against the booking, counted from one, as the other types number theirs.</summary>
    public string RecordNumber { get; set; } = "";

    /// <summary>
    /// TARSC's own transaction number. Left blank on the way in — the booking has not been through
    /// accounts yet, and inventing one would tie this to a transaction that does not exist.
    /// </summary>
    public string TransNo { get; set; } = "";

    /// <summary>The currency the customer pays the tax in, which is usually not sterling.</summary>
    public string CurrCode { get; set; } = "";

    /// <summary>The amount in that currency.</summary>
    public string CurrValue { get; set; } = "";

    public string ExchangeRate { get; set; } = "";

    /// <summary>The same amount in sterling, which is what the booking is accounted in.</summary>
    public string GBPValue { get; set; } = "";

    public string Initials { get; set; } = "";
}

public static class ResortTaxRecordExtensions
{
    /// <summary>
    /// The taxes an itinerary carries, as TARSC's rows.
    ///
    /// A tax with no amount at all is dropped. The editor adds an empty row for the agent to type into
    /// and leaves it there if they do not, so sending them would put zero-value taxes on every booking.
    ///
    /// Note what cannot go across: the itinerary gives each tax a description — "CMA resort tax", "City
    /// tax" — and TARSC's resort tax has no column for one. The amount and the currency are all that
    /// arrive, so a booking with two taxes in the same currency shows two indistinguishable lines.
    /// </summary>
    public static IEnumerable<ResortTaxRecord> MapFromDomain(
        IEnumerable<Tax> taxes, string fileNumber, string initials)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var recordNumber = 1;

        foreach (var tax in taxes ?? [])
        {
            if (tax.Amount == 0m && tax.ConvertedAmount == 0m)
                continue;

            yield return new ResortTaxRecord
            {
                FileNumber = fileNumber,
                RecordNumber = recordNumber++.ToString(CultureInfo.InvariantCulture),
                TransNo = "",
                CurrCode = tax.FromCurrency ?? "",
                CurrValue = Money(tax.Amount),

                // Derived, because the itinerary records the two amounts rather than the rate between
                // them. Blank rather than zero where it cannot be worked out: a zero rate would read as
                // a real rate of nothing and value the tax at nothing.
                ExchangeRate = ExchangeRateOf(tax),

                // What the booking is accounted in. Falls back to the paid amount where the itinerary
                // gives no conversion, which is right when the tax was in sterling to begin with.
                GBPValue = Money(tax.ConvertedAmount == 0m ? tax.Amount : tax.ConvertedAmount),

                Initials = initials ?? ""
            };
        }
    }

    private static string ExchangeRateOf(Tax tax) =>
        tax.Amount == 0m || tax.ConvertedAmount == 0m
            ? ""
            : Money(tax.ConvertedAmount / tax.Amount);

    private static string Money(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
