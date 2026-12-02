using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Booking.Core.Costs.Contracts;
using Huxley.Core.LegacyHelpers;
using Huxley.Hosting.Core;
using Huxley.Legacy.VslRuntime.Client;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Costs.Data;

public interface ICostRepository
{
    Task<bool> InsertCosts(CreateBookingDto booking, string fileNumber);
    Task<IEnumerable<CostViewDto>> GetCostsForFileNo(string fileNo);

    /// <summary>
    /// What TARSC does after costs are added: payments to the companies on the cost list, then the balance
    /// due date. See <see cref="CostRepository.RunCostHousekeeping"/>.
    /// </summary>
    Task RunCostHousekeeping(string fileNumber);
}

public class CostRepository(
    ILogger<CostRepository> logger,
    IHuxleyVslRuntimeApiClient client,
    HuxleyContext context
    ) : ICostRepository
{
    public async Task<bool> InsertCosts(CreateBookingDto booking, string fileNumber)
    {
        var costRecords = booking.Costs.Select(c => CostRecord.MapFromDto(c, fileNumber)).ToList();
        var xml = costRecords.ToDataSet(
            dataSetName: "dsTarscBookingCostList",
            tableName: "dtCost"
            ).GetXml();
        var result = await client.ExecuteRunFile(
            context.Tenant.TarscServerAddress,
            context.Tenant.TarscServerPort,
            "TARSCWS_V6\\-ADDCOST.RUN",
            xml
        );
        
        // check for errors
        if(result.ErrorOccurred)
            throw new Exception("Error occurred while inserting costs: " + result.Message);

        return await Task.FromResult(true);
    }

    /// <summary>
    /// The two run files the TARSC web service calls every time it adds costs (fnInsertBookingCostList in
    /// Vertical.Tarsc.WebService), which this service skipped by going to -ADDCOST.RUN directly:
    ///
    ///   -CKDUEDT.RUN  moves the balance due date to the earliest any of those companies needs, where the
    ///                 tenant has flag 55 set. It decides that itself, so it is always called.
    ///   -AUTOMRK.RUN  housekeeping for payments to the companies on the cost list. Without it the costs are
    ///                 on the file but the payments to those suppliers are not set up.
    ///
    /// Same order as the web service: fnInsertBookingCostList checks the balance due date first, then marks
    /// the payments. Throws on the first that fails, naming it.
    /// </summary>
    public async Task RunCostHousekeeping(string fileNumber)
    {
        var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNumber.Trim()}</BOOKING_REFERENCE></ROOT>";

        foreach (var (runFile, describedAs) in new[]
                 {
                     ("TARSCWS_V6\\-CKDUEDT.RUN", "checking the balance due date"),
                     ("TARSCWS_V6\\-AUTOMRK.RUN", "setting up payments to the suppliers")
                 })
        {
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                runFile,
                inputXml);

            if (result.ErrorOccurred)
                throw new Exception($"Error occurred while {describedAs} on booking {fileNumber}: {result.Message}");
        }
    }

    public async Task<IEnumerable<CostViewDto>> GetCostsForFileNo(string fileNo)
    {
        try
        {
            // get the costs from the runtime
            var inputXml = $"<ROOT><BOOKING_REFERENCE>{fileNo}</BOOKING_REFERENCE></ROOT>";
            var result = await client.ExecuteRunFile(
                context.Tenant.TarscServerAddress,
                context.Tenant.TarscServerPort,
                "TARSCWS_V6\\-COSTLST.RUN",
                inputXml
            );
            
            // check for errors
            if(result.ErrorOccurred)
                throw new Exception("Error occurred while fetching costs: " + result.Message);

            // deserialize the output xml
            var costRecords = result.OutputXml.DeserializeXmlToEnumerableOf<CostRecord>();
            
            // map to costs and return
            return costRecords.Select(cr => cr.ToCost()).ToList();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to get costs for file number {FileNo}", fileNo);
            throw;
        }
    }
}