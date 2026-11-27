using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Booking.Core.Helpers;

namespace Huxley.Booking.Core.Bookings.Data;

public class BookingRecord
{
    // Page 1
    public string TarscInitials { get; set; }
    public string BranchNumber { get; set; }
    public string LeadCompany { get; set; }
    public string AnalysisCode { get; set; }
    public string SecondaryCode { get; set; }
    public string TertiaryCode { get; set; }
    public string SubTertiaryCode { get; set; }
    public string MarketingCode => $"{SecondaryCode}/{TertiaryCode}/{SubTertiaryCode}";
    public string DeparturePoint { get; set; }
    public string DestinationPoint { get; set; }
    public string DepartureDate { get; set; }
    public string Duration { get; set; }
    public string LeadCompanyReference { get; set; }
    public string SubReference { get; set; }

    /// <summary>
    /// The lead company's brochure, at most 10 characters in dsTarscBooking. The CRM's export sent "NONE" when
    /// the quote had none (TarscPackageBookingMapping), and left out entirely TARSC filled in a default letter
    /// of its own, which agents read as a brochure code nobody chose (Faye's #105, Tracy's #113 and #115).
    /// </summary>
    public string BrochureCode { get; set; }

    // Page 2
    public string Hotel { get; set; }
    public string Board { get; set; }
    public string AccommodationRemark1 { get; set; }

    // Contact info
    public string AddressLine1 { get; set; }
    public string AddressLine2 { get; set; }
    public string AddressLine3 { get; set; }
    public string AddressLine4 { get; set; }
    public string Phone { get; set; }
    public string AlternativePhone { get; set; }

    // Other Info
    public string DataProtectionFlag1 { get; set; }
    public string DataProtectionFlag2 { get; set; }

    /// <summary>
    /// "Y" marks the file confidential: a surprise booking, which nobody should contact the customer at home about.
    /// After the two consent flags, where dsTarscBooking.dtBooking and the CRM's export (TarscPackageBookingMapping)
    /// both have it. Without it no file from this service was ever marked (Faye's #218).
    /// </summary>
    public string ConfidentialFlag { get; set; }

    /// <summary>
    /// How the customer prefers to be written to. A single character in TARSC —
    /// dsTarscBooking.dtBooking.PreferredMailingType is MaxLength 1 — so it is a code, not free text.
    /// The CRM holds the same thing on the customer and its own TARSC export has always sent it.
    /// </summary>
    public string PreferredMailingType { get; set; }

    public static BookingRecord MapFromDto(CreateBookingDto dto)
    {
        return new BookingRecord()
        {
            TarscInitials = dto.AgentInitials,
            BranchNumber = dto.BranchNumber,
            LeadCompany = dto.LeadSupplier,
            AnalysisCode = dto.PrimaryCode,
            SecondaryCode = dto.SecondaryCode,
            TertiaryCode = dto.TertiaryCode,
            SubTertiaryCode = dto.SubTertiaryCode,
            DeparturePoint = dto.DeparturePoint,
            DestinationPoint = dto.ArrivalPoint,
            DepartureDate = dto.DepartureDate,
            Duration = dto.Duration,
            LeadCompanyReference = dto.Reference1,
            SubReference = dto.Reference2,
            BrochureCode = string.IsNullOrWhiteSpace(dto.BrochureCode) ? "NONE" : dto.BrochureCode.Trim().TrimLength(10),
            Hotel = dto.HotelName,
            Board = dto.BoardBasis,
            AccommodationRemark1 = dto.RoomType,
            AddressLine1 = dto.AddressLine1,
            AddressLine2 = dto.AddressLine2,
            AddressLine3 = dto.AddressLine3,
            AddressLine4 = dto.AddressLine4,
            Phone = dto.PrimaryPhoneNumber,
            AlternativePhone = dto.SecondaryPhoneNumber,
            DataProtectionFlag1 = dto.DpaFlag1,
            DataProtectionFlag2 = dto.DpaFlag2,
            ConfidentialFlag = string.Equals(dto.ConfidentialFlag?.Trim(), "Y", StringComparison.OrdinalIgnoreCase) ? "Y" : "N",
            PreferredMailingType = dto.PreferredMailingType
        };
    }
}