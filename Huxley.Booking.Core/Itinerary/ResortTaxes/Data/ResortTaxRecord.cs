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
    ///
    /// A tax with no amount in pounds is left off too (see <see cref="SidesOf"/>). The handoff refuses one
    /// before a booking is made, so only a later re-sync of an itinerary edited since can bring one here, and
    /// leaving it off is better than writing a foreign amount into the column TARSC accounts in pounds.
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

            if (SidesOf(tax) is not { } sides)
                continue;

            yield return new ResortTaxRecord
            {
                FileNumber = fileNumber,
                RecordNumber = recordNumber++.ToString(CultureInfo.InvariantCulture),
                TransNo = "",
                CurrCode = sides.Currency,
                CurrValue = Money(sides.Local),

                // Derived, because the itinerary records the two amounts rather than the rate between
                // them. Blank rather than zero where it cannot be worked out: a zero rate would read as
                // a real rate of nothing and value the tax at nothing.
                ExchangeRate = ExchangeRateOf(sides),

                // What the booking is accounted in.
                GBPValue = Money(sides.Sterling),

                Initials = initials ?? ""
            };
        }
    }

    /// <summary>
    /// Which side of the agent's conversion is the tax as the customer pays it, and which is the same tax in
    /// pounds.
    ///
    /// The editor converts either way round — "23.60 EUR = 20.00 GBP", or "20.00 GBP = 23.60 EUR" with its swap
    /// button. This used to take the first side as the local tax and the second as sterling whatever the
    /// currencies said, so a tax entered the second way reached TARSC as a GBP tax worth £23.60, and the
    /// confirmation read "1 GBP = 1.1800 GBP" (Mohammed's item 25). Now sterling is whichever side is GBP:
    /// <list type="bullet">
    /// <item>From GBP, converted to another currency: that currency is the local tax, the GBP amount is sterling.</item>
    /// <item>From GBP and not converted to anything else: a tax in pounds, which is both.</item>
    /// <item>From another currency, converted to GBP: the first side is the local tax, the converted amount sterling.</item>
    /// <item>Anything else has no amount in pounds — a foreign tax never converted, or one converted between two
    /// foreign currencies — so null.</item>
    /// </list>
    /// A currency left blank is taken as GBP, the editor's base currency and what this has always assumed of one.
    /// </summary>
    internal static TaxSides? SidesOf(Tax tax)
    {
        var from = CurrencyOf(tax.FromCurrency);
        var to = CurrencyOf(tax.ToCurrency);
        var converted = tax.ConvertedAmount != 0m;

        if (from == Sterling)
            return to != Sterling && converted
                ? new TaxSides(to, tax.ConvertedAmount, tax.Amount)
                : new TaxSides(Sterling, tax.Amount, tax.Amount);

        if (to == Sterling && converted)
            return new TaxSides(from, tax.Amount, tax.ConvertedAmount);

        return null;
    }

    /// <summary>One tax as TARSC holds it: the local currency and amount, and the same in pounds.</summary>
    internal readonly record struct TaxSides(string Currency, decimal Local, decimal Sterling);

    private const string Sterling = "GBP";

    private static string CurrencyOf(string? code) =>
        string.IsNullOrWhiteSpace(code) ? Sterling : code.Trim().ToUpperInvariant();

    /// <summary>
    /// Pounds to one unit of the local currency — 0.8475 for a euro at 1.18 to the pound. The way round the CRM's
    /// own export always sent it (its tax form worked pounds out as rate × local amount) and VTARSC's resort tax
    /// page reads it, so a file's rate means the same whichever of them wrote it.
    /// </summary>
    private static string ExchangeRateOf(TaxSides sides) =>
        sides.Local == 0m || sides.Sterling == 0m
            ? ""
            : Money(sides.Sterling / sides.Local);

    private static string Money(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}
