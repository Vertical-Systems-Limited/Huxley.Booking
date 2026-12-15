using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Legacy.VslRuntime.Client;

namespace Huxley.Booking.Core.Itinerary;

/// <summary>
/// Taking a booking's itinerary lines of one kind back off its TARSC file.
///
/// Every type does this the same way, so it is done once here rather than nine times. TARSC's delete run
/// files take the same dataset the add ones do — they remove the rows you hand them rather than everything
/// on the file — so a delete is a read followed by handing those rows straight back.
///
/// Reading first is also what makes it safe to call on a file with nothing on it: no rows read means no
/// call made, rather than a run file asked to delete an empty set.
/// </summary>
internal static class ItineraryLines
{
    /// <summary>
    /// Deletes every line of one type from a booking's file (or the ones <paramref name="which"/> picks), and
    /// says how many went.
    ///
    /// <paramref name="readRunFile"/> and <paramref name="deleteRunFile"/> are the matching pair for the
    /// type — TARSC names them symmetrically, so accommodation reads with -ITINACC and deletes with
    /// -DACCITN. The dataset and table names must be the same ones the type's insert uses, because the run
    /// files read the rows out of the XML by those names.
    ///
    /// <paramref name="ignoreProperties"/> is for a record that carries more than the dataset does — fields
    /// the read run file returns that the delete one does not take. Left out, every property is sent.
    ///
    /// <paramref name="which"/> picks the lines to take off when not all of them should go. Left out, every
    /// line read goes.
    /// </summary>
    public static async Task<int> Delete<TRecord>(
        IHuxleyVslRuntimeApiClient client,
        HuxleyContext context,
        string readRunFile,
        string deleteRunFile,
        string dataSetName,
        string tableName,
        string fileNumber,
        string describedAs,
        string[] ignoreProperties = null,
        Func<TRecord, bool> which = null) where TRecord : new()
    {
        var existing = await Read<TRecord>(client, context, readRunFile, fileNumber, describedAs);
        if (which != null)
            existing = existing.Where(which).ToList();
        if (existing.Count == 0)
            return 0;

        var xml = existing
            .ToDataSet(dataSetName: dataSetName, tableName: tableName, ignoreProperties: ignoreProperties)
            .GetXml();

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            deleteRunFile,
            xml);

        if (result.ErrorOccurred)
            throw new Exception($"Error occurred while deleting {describedAs} itinerary: {result.Message}");

        return existing.Count;
    }

    /// <summary>
    /// The file's existing lines of one type, as TARSC's own records rather than the domain shape. The raw
    /// records are what the delete needs: they carry the line ids TARSC identifies a row by, and mapping
    /// to the domain and back would drop them.
    /// </summary>
    private static async Task<List<TRecord>> Read<TRecord>(
        IHuxleyVslRuntimeApiClient client,
        HuxleyContext context,
        string readRunFile,
        string fileNumber,
        string describedAs) where TRecord : new()
    {
        var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNumber}</BOOKING_REFERENCE></ROOT>";

        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            readRunFile,
            inputXml);

        if (result.ErrorOccurred)
            throw new Exception($"Error occurred while reading {describedAs} itinerary to delete it: {result.Message}");

        return result.OutputXml.DeserializeXmlToEnumerableOf<TRecord>().ToList();
    }
}
