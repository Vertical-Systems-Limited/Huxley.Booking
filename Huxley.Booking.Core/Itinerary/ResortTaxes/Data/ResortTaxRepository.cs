using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Itinerary.Domain.Taxes;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.ResortTaxes.Data;

/// <summary>
/// The resort taxes on a booking.
///
/// Not an itinerary line, despite travelling with the itinerary. TARSC keeps resort tax under Add &gt;
/// Resort Tax on the booking rather than among the itinerary, which is why it has run files of its own
/// (-RESTAX to save, -LSTRTAX to read, -DELREST to remove) and is not one of the -A*ITN / -ITIN* pairs.
///
/// It reaches us on the accommodation: the editor collects taxes against a hotel stay, and a package's
/// taxes are mapped onto its nested accommodation, so both arrive the same way.
/// </summary>
public interface IResortTaxRepository
{
    /// <summary>
    /// Puts the taxes on the booking. <paramref name="initials"/> is the agent the booking is made
    /// under, as the cost lines record theirs.
    /// </summary>
    Task<bool> InsertResortTaxes(IEnumerable<Tax> taxes, string fileNumber, string initials);

    /// <summary>Takes every resort tax off the file, and says how many went.</summary>
    Task<int> DeleteResortTaxes(string fileNumber);
}

public class ResortTaxRepository(ILogger<BookingRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context) : IResortTaxRepository
{
    private const string DataSetName = "dsTarscBookingResortTax";
    private const string TableName = "dtResortTax";

    public async Task<bool> InsertResortTaxes(IEnumerable<Tax> taxes, string fileNumber, string initials)
    {
        var records = ResortTaxRecordExtensions.MapFromDomain(taxes, fileNumber, initials).ToList();
        if (records.Count == 0)
            return true;

        var xml = records.ToDataSet(dataSetName: DataSetName, tableName: TableName).GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-RESTAX.RUN",
            xml
        );

        if (result.ErrorOccurred)
            throw new Exception("Error occurred while inserting resort tax: " + result.Message);

        logger.LogInformation("Wrote {Count} resort tax lines to booking {FileNumber}",
            records.Count, fileNumber);

        return true;
    }

    /// <summary>
    /// Reads the file's taxes and hands those rows straight back to the delete run file, the same way the
    /// itinerary types do — see <see cref="ItineraryLines"/> for why a delete is a read first.
    /// </summary>
    public Task<int> DeleteResortTaxes(string fileNumber) =>
        ItineraryLines.Delete<ResortTaxRecord>(
            client,
            context,
            readRunFile: "TARSCWS_V6\\-LSTRTAX.RUN",
            deleteRunFile: "TARSCWS_V6\\-DELREST.RUN",
            dataSetName: DataSetName,
            tableName: TableName,
            fileNumber: fileNumber,
            describedAs: "resort tax");
}
