using Huxley.Itinerary.Domain;
using Huxley.Itinerary.Domain.ChannelCrossings;
using Huxley.Itinerary.Domain.ChannelCrossings.Contracts;
using Huxley.Itinerary.Domain.Ferries.Contracts;
using Huxley.Itinerary.Domain.Transports;
using Huxley.Itinerary.Domain.Transports.Contracts;

namespace Huxley.Booking.Core.Itinerary.Transports;

/// <summary>
/// Everything on an itinerary that TARSC records as a transport leg.
///
/// TARSC has exactly one insert that carries vehicle details — <c>-ATRPITN.RUN</c>, the transport
/// itinerary — and no ferry insert at all: <c>-ITINFRY.RUN</c> only reads. Vertical.Crm agrees. Its TARSC
/// export has no ferry mapping of any kind, only a crossing mapping that writes the transport itinerary
/// with <c>TransportType</c> set to the string "Ferry" or "Rail". So a ferry, a channel crossing and the
/// deprecated Transport item all end up here.
///
/// They are gathered into one list deliberately. <see cref="TransportRecordExtensions.MapFromDomain"/>
/// numbers TransportId from 1 on each call, so inserting each type separately would put three different
/// legs all called "1" on the same file.
/// </summary>
public static class TransportLegs
{
    /// <summary>
    /// One leg per segment, in the order Domain holds them. A return crossing is two legs sharing one
    /// vehicle, which is why the vehicle details sit on the item rather than the segment.
    /// </summary>
    public static Transport[] From(ItineraryItemDto[]? items)
    {
        var all = items ?? [];

        return
        [
            .. all.OfType<TransportDto>().Select(d => d.ToDomain()),
            .. all.OfType<FerryDto>().SelectMany(LegsOf),
            .. all.OfType<ChannelCrossingDto>().SelectMany(LegsOf)
        ];
    }

    private static IEnumerable<Transport> LegsOf(FerryDto ferry) =>
        (ferry.Segments ?? []).Select(segment => Leg(
            ferry,
            // A ferry is a crossing by boat, and "Ferry" is TARSC's own word for it.
            transportType: "Ferry",
            carrier: segment.Operator,
            departPoint: segment.DeparturePoint,
            departAt: segment.DepartureDate,
            arrivalPoint: segment.Arrival,
            arriveAt: segment.ArrivalDate,
            registration: ferry.VehicleRegistration,
            length: ferry.VehicleLength,
            description: ferry.VehicleDescription));

    private static IEnumerable<Transport> LegsOf(ChannelCrossingDto crossing) =>
        (crossing.Segments ?? []).Select(segment => Leg(
            crossing,
            transportType: TransportTypeOf(crossing.CrossingType),
            carrier: segment.Operator,
            departPoint: segment.DeparturePoint,
            departAt: segment.DepartureDate,
            arrivalPoint: segment.Arrival,
            arriveAt: segment.ArrivalDate,
            registration: crossing.VehicleRegistration,
            length: crossing.VehicleLength,
            description: crossing.VehicleDescription));

    /// <summary>
    /// A tunnel crossing is "Rail" to TARSC — the value Vertical.Crm's crossing form has always sent for a
    /// shuttle, because the vehicle travels on a train.
    ///
    /// This is the <c>TransportType</c> field on the transport itinerary, NOT a reason to use TARSC's rail
    /// itinerary. That one has no vehicle fields at all, so sending a tunnel crossing there would silently
    /// drop the registration, length and description.
    /// </summary>
    private static string TransportTypeOf(CrossingType crossingType) =>
        crossingType == CrossingType.Tunnel ? "Rail" : "Ferry";

    private static Transport Leg(
        ItineraryItemDto item,
        string transportType,
        string? carrier,
        string? departPoint,
        DateTime departAt,
        string? arrivalPoint,
        DateTime arriveAt,
        string? registration,
        string? length,
        string? description)
    {
        var leg = Transport.Create(carrier ?? "", departPoint ?? "", departAt, arrivalPoint ?? "", arriveAt);

        leg.TransportType = transportType;

        // Separately, unlike Vertical.Crm's mapping, which sets both VehicleLength and VehicleDescription
        // from one VehicleDetails field and so sends TARSC the length twice.
        leg.VehicleRegistration = registration ?? "";
        leg.VehicleLength = length ?? "";
        leg.VehicleDescription = description ?? "";

        // Who is paid and against what, from the item rather than the leg: both halves of a return
        // crossing are the one purchase.
        leg.PayeeCompany = item.Supplier ?? "";
        leg.Reference = item.Reference ?? "";

        // The remarks ride on the customer's documents, so the customer's notes are what belongs here.
        leg.Remarks = item.CustomerNotes ?? "";

        return leg;
    }
}
