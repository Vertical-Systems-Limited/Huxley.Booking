using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.Transfers;
using Huxley.Itinerary.Domain.Transfers.Contracts;

namespace Huxley.Booking.Core.Itinerary.Transfers.Data;

public class TransferRecord
{
    public string TransferId { get; set; }
    public string FileNumber { get; set; }
    public string PayeeCompany { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string DepartPoint { get; set; }
    public string ArrivalPoint { get; set; }
    public string ArrivalAddressLine1 { get; set; }
    public string ArrivalAddressLine2 { get; set; }
    public string ArrivalAddressLine3 { get; set; }
    public string ArrivalAddressLine4 { get; set; }
    public string PickupDate { get; set; }
    public string PickupTime { get; set; }
    public string TransportType { get; set; }
    public string LocalAgent { get; set; }
    public string SpecialRequests { get; set; }
    public string Remarks { get; set; }
}

public static class TransferRecordExtensions
{
    public static IEnumerable<TransferRecord> MapFromDomain(IEnumerable<Transfer> transfers, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var transfer in transfers)
        {
            yield return new TransferRecord
            {
                TransferId = rowNumber++.ToString(),
                FileNumber = fileNumber,
                PayeeCompany = transfer.Supplier,
                PayeeCompanyReference = transfer.Reference,
                DepartPoint = transfer.PickUpLocation,
                ArrivalPoint = transfer.DropOffLocation,
                ArrivalAddressLine1 = "",
                ArrivalAddressLine2 = "",
                ArrivalAddressLine3 = "",
                ArrivalAddressLine4 = "",
                PickupDate = transfer.PickUpDateTime.ToTarscDate(),
                PickupTime = transfer.TimeFrom.ToTarscTime(),
                TransportType = transfer.VehicleType,
                LocalAgent = "",
                SpecialRequests = transfer.SpecialRequests,
                // The customer's notes, never the agent's: TARSC prints remarks on the customer's documents (Faye's
                // #234). See AccommodationRecord.
                Remarks = transfer.CustomerNotes.ToTarscRemark()
            };
        }
    }

    public static Transfer ToTransfer(this TransferRecord record)
    {
        if (record == null)
            throw new ArgumentNullException(nameof(record));

        return new TransferDto
        {
            PickUpLocation = record.DepartPoint ?? "",
            DropOffLocation = record.ArrivalPoint ?? "",
            PickUpDateTime = record.PickupDate.ParseDateOnly(),
            VehicleType = record.TransportType ?? "",
            TimeFrom = record.PickupTime.ParseTimeOnly(),
            Supplier = record.PayeeCompany,
            Reference = record.PayeeCompanyReference,
            SpecialRequests = record.SpecialRequests
        }.ToDomain();
    }

    public static IEnumerable<Transfer> ToTransfers(this IEnumerable<TransferRecord> records)
    {
        return records.Select(r => r.ToTransfer());
    }
}