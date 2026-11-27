using Huxley.Booking.Core.Costs.Contracts;
using Huxley.Booking.Core.Passengers.Contracts;
using Huxley.Itinerary.Domain;

namespace Huxley.Booking.Core.Bookings.Contracts;

public class CreateBookingDto
{
    // Page 1
    public string AgentInitials { get; set; }
    public string BranchNumber { get; set; }
    public string LeadSupplier { get; set; }
    public string PrimaryCode { get; set; }
    public string SecondaryCode { get; set; }
    public string TertiaryCode { get; set; }
    public string SubTertiaryCode { get; set; }
    public string DeparturePoint { get; set; }
    public string ArrivalPoint { get; set; }
    public string DepartureDate { get; set; }
    public string Duration { get; set; }
    public string Reference1 { get; set; }
    public string Reference2 { get; set; }

    /// <summary>The lead supplier's brochure code. Blank goes to TARSC as "NONE", as the CRM's export sent it.</summary>
    public string BrochureCode { get; set; }

    // Page 2
    public string HotelName { get; set; }
    public string BoardBasis { get; set; }
    public string RoomType { get; set; }

    // Contact info
    public string AddressLine1 { get; set; }
    public string AddressLine2 { get; set; }
    public string AddressLine3 { get; set; }
    public string AddressLine4 { get; set; }
    public string PrimaryPhoneNumber { get; set; }
    public string SecondaryPhoneNumber { get; set; }

    // Other Info
    public string DpaFlag1 { get; set; }
    public string DpaFlag2 { get; set; }

    /// <summary>
    /// When each consent was last put to the customer, as "yyyy-MM-dd". Blank where it was never asked,
    /// and then nothing is written.
    ///
    /// Separate from the flags because TARSC keeps them separately: the booking write takes the answers,
    /// and each date is set afterwards by its own call. Sent together here so a caller does not have to
    /// know that.
    ///
    /// An answer with no date against it is what these solve — a consent given this morning and one
    /// given three years ago look identical on the booking otherwise, which is the thing an audit asks
    /// about.
    /// </summary>
    public string DpaDate1 { get; set; }
    public string DpaDate2 { get; set; }

    /// <summary>
    /// How the customer prefers to be written to, as the single-character code TARSC stores
    /// (dtBooking.PreferredMailingType is MaxLength 1). Blank when the caller does not know, which leaves
    /// the booking as TARSC would have had it anyway.
    /// </summary>
    public string PreferredMailingType { get; set; }

    /// <summary>
    /// "Y" for a confidential file, which is what a surprise booking is in TARSC (dtBooking.ConfidentialFlag,
    /// MaxLength 1). Anything else, blank included, is sent as "N", as the CRM's own export always sent one or the
    /// other (TarscPackageBookingMapping).
    /// </summary>
    public string ConfidentialFlag { get; set; }

    // Collections
    public CreatePassengerDto[] Passengers { get; set; }
    public CreateCostDto[] Costs { get; set; }
    
    public ItineraryItemDto[] Itinerary { get; set; }

    /// <summary>
    /// A note for the file's List Amends, written once the file exists — the CRM handoff sends which quote,
    /// customer and brand the booking came from. Blank writes nothing. TARSC holds 72 characters.
    /// </summary>
    public string AmendmentNote { get; set; }
}



