using Huxley.Booking.Core.Helpers;
using Huxley.Itinerary.Domain.CarHires;
using Huxley.Itinerary.Domain.CarHires.Contracts;

namespace Huxley.Booking.Core.Itinerary.CarHires.Data;

public class CarHireRecord
{
    public string CarHireId { get; set; }
    public string FileNumber { get; set; }
    public string PayeeCompanyReference { get; set; }
    public string PayeeCompany { get; set; }
    public string DepartPoint { get; set; }
    public string PickupDate { get; set; }
    public string PickupTime { get; set; }
    public string ArrivalPoint { get; set; }
    public string DropOffDate { get; set; }
    public string DropOffTime { get; set; }
    public string CarHireCompany { get; set; }
    public string CarType { get; set; }
    public string Group { get; set; }
    public string Plan { get; set; }
    public string Driver { get; set; }
    public string CDW { get; set; }
    public string TheftProtection { get; set; }
    public string TaxOtherCharges { get; set; }
    public string SpecialRequests { get; set; }
    public string Remarks { get; set; }
}

public static class CarHireRecordExtensions
{
    public static IEnumerable<CarHireRecord> MapFromDomain(IEnumerable<CarHire> carHires, string fileNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileNumber);

        var rowNumber = 1;
        foreach (var carHire in carHires)
        {
            yield return new CarHireRecord
            {
                CarHireId = rowNumber++.ToString(),
                FileNumber = fileNumber,
                PayeeCompany = carHire.Supplier,
                PayeeCompanyReference = carHire.Reference,
                DepartPoint = carHire.PickupLocation,
                PickupDate = carHire.PickupDateTime.ToTarscDate(),
                PickupTime = carHire.PickupDateTime.ToTarscTime(),
                ArrivalPoint = carHire.DropOffLocation,
                DropOffDate = carHire.DropOffDateTime.ToTarscDate(),
                DropOffTime = carHire.DropOffDateTime.ToTarscTime(),
                CarHireCompany = carHire.CarHireCompany,
                CarType = carHire.CarType,
                Group = carHire.Group,
                Plan = carHire.Plan,
                Driver = carHire.Driver,
                CDW = carHire.Cdw.BoolToString(),
                TheftProtection = carHire.TheftProtection.BoolToString(),
                TaxOtherCharges = carHire.TaxOtherCharges.BoolToString(),
                SpecialRequests = carHire.SpecialRequests,
                Remarks = carHire.Remarks
            };
        }
    }

    public static IEnumerable<CarHire> ToDomainModels(this IEnumerable<CarHireRecord> records)
    {
        return records.Select(r => r.ToDomain());
    }

    public static CarHire ToDomain(this CarHireRecord record)
    {
        return new CarHireDto
        {
            CarHireCompany = record.CarHireCompany,
            CarType = record.CarType,
            PickupLocation = record.DepartPoint,
            PickupDateTime = record.PickupDate.ParseDateTime(record.PickupTime),
            DropOffLocation = record.ArrivalPoint,
            DropOffDateTime = record.DropOffDate.ParseDateTime(record.DropOffTime),
            Group = record.Group,
            Plan = record.Plan,
            Driver = record.Driver,
            SpecialRequests = record.SpecialRequests,
            Remarks = record.Remarks,
            Supplier = record.PayeeCompany,
            Reference = record.PayeeCompanyReference,
            Cdw = record.CDW.StringToBool(),
            TheftProtection = record.TheftProtection.StringToBool(),
            TaxOtherCharges = record.TaxOtherCharges.StringToBool()
        }.ToDomain();
    }
}