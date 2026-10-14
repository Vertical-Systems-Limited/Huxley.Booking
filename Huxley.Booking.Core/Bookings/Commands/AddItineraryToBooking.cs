using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary;
using Huxley.Booking.Core.Itinerary.Accommodations.Queries;
using Huxley.Booking.Core.Itinerary.CarHires.Queries;
using Huxley.Booking.Core.Itinerary.Cruises.Queries;
using Huxley.Booking.Core.Itinerary.ExtraNotes.Queries;
using Huxley.Booking.Core.Itinerary.Flights.Queries;
using Huxley.Booking.Core.Itinerary.Rails.Queries;
using Huxley.Booking.Core.Itinerary.Transfers.Queries;
using Huxley.Booking.Core.Itinerary.Transports;
using Huxley.Booking.Core.Itinerary.Transports.Queries;
using Huxley.Core;
using Huxley.Itinerary.Domain;
using Huxley.Itinerary.Domain.Accommodations.Contracts;
using Huxley.Itinerary.Domain.CarHires.Contracts;
using Huxley.Itinerary.Domain.Cruises.Contracts;
using Huxley.Itinerary.Domain.ExtraNotes.Contracts;
using Huxley.Itinerary.Domain.Flights.Contracts;
using Huxley.Booking.Core.Itinerary.ResortTaxes.Queries;
using Huxley.Itinerary.Domain.Groups.Contracts;
using Huxley.Itinerary.Domain.Packages.Contracts;
using Huxley.Itinerary.Domain.Rails.Contracts;
using Huxley.Itinerary.Domain.Taxes;
using Huxley.Itinerary.Domain.Taxes.Contracts;
using Huxley.Itinerary.Domain.Transfers.Contracts;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Bookings.Commands;

/// <summary>
/// Writes itinerary lines onto a booking file that already exists.
///
/// This is the only path that adds an itinerary. A new booking uses it once the file has been created, and
/// re-syncing an existing one uses it after its lines have been deleted — adding is adding, so there is no
/// second implementation to drift.
///
/// It does not clear what is already there. Lines are added to whatever the file holds, so a caller that
/// means to replace an itinerary deletes first; see <see cref="DeleteItineraryFromBooking"/>.
/// </summary>
public class AddItineraryToBooking(
    ILogger<AddItineraryToBooking> logger,
    IValidator<AddItineraryToBookingRequest> validator,
    IMediator mediator
    )
    : IRequestHandler<AddItineraryToBookingRequest, Result<AddItineraryToBookingResponse>>
{
    public async Task<Result<AddItineraryToBookingResponse>> Handle(AddItineraryToBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return AddItineraryToBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            var failed = await Write(request.Itinerary ?? [], request.FileNumber, request.Initials ?? "", cancellationToken);

            return failed.Length == 0
                ? AddItineraryToBookingResponse.CreateSuccess()
                : AddItineraryToBookingResponse.CreatePartialSuccess(failed);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed adding the itinerary to booking {FileNumber}", request.FileNumber);
            return AddItineraryToBookingResponse.CreatePartialSuccess(["itinerary"]);
        }
    }

    /// <summary>
    /// Writes the itinerary lines, one item type at a time. The booking file already exists by this
    /// point, so a failure here cannot be undone — each type is attempted and the ones that failed are
    /// named, rather than abandoning the rest and leaving an emptier file than necessary.
    /// </summary>
    private async Task<string[]> Write(ItineraryItemDto[] items, string fileNumber, string initials, CancellationToken cancellationToken)
    {
        if (items.Length == 0)
            return [];

        var failures = new List<string>();

        await WriteType(items.OfType<AccommodationDto>().Select(d => d.ToDomain()).ToArray(), "accommodation",
            list => new InsertAccommodationForBookingRequest { FileNumber = fileNumber, Accommodations = list });

        await WriteType(items.OfType<FlightDto>().Select(d => d.ToDomain()).ToArray(), "flights",
            list => new InsertFlightForBookingRequest { FileNumber = fileNumber, Flights = list });

        await WriteType(items.OfType<TransferDto>().Select(d => d.ToDomain()).ToArray(), "transfers",
            list => new InsertTransferForBookingRequest { FileNumber = fileNumber, Transfers = list });

        await WriteType(items.OfType<CarHireDto>().Select(d => d.ToDomain()).ToArray(), "car hire",
            list => new InsertCarHireForBookingRequest { FileNumber = fileNumber, CarHires = list });

        // Ferries, channel crossings and the deprecated Transport item are all one thing to TARSC: a
        // transport leg. TransportLegs gathers them so their TransportIds are numbered once, together.
        await WriteType(TransportLegs.From(items), "crossings",
            list => new InsertTransportForBookingRequest { FileNumber = fileNumber, Transports = list });

        await WriteType(items.OfType<RailDto>().Select(d => d.ToDomain()).ToArray(), "rail journeys",
            list => new InsertRailForBookingRequest { FileNumber = fileNumber, Rails = list });

        await WriteType(items.OfType<CruiseDto>().Select(d => d.ToDomain()).ToArray(), "cruise",
            list => new InsertCruiseForBookingRequest { FileNumber = fileNumber, Cruises = list });

        await WriteType(items.OfType<ExtraNoteDto>().Select(d => d.ToDomain()).ToArray(), "extra notes",
            list => new InsertExtraNoteForBookingRequest { FileNumber = fileNumber, ExtraNotes = list });

        // Not an itinerary line: TARSC files resort tax under Add > Resort Tax on the booking. It travels
        // with the itinerary because that is where it is entered — against a hotel stay — so it is sent
        // here with the rest rather than being a separate step a caller could forget.
        await WriteType(ResortTaxesIn(items), "resort tax",
            list => new InsertResortTaxForBookingRequest
            {
                FileNumber = fileNumber,
                Taxes = list,
                Initials = initials
            });

        return failures.ToArray();

        async Task WriteType<TDomain, TResponse>(
            TDomain[] list,
            string describedAs,
            Func<TDomain[], IRequest<Result<TResponse>>> toRequest)
            where TResponse : IInsertItineraryResponse
        {
            if (list.Length == 0)
                return;

            var result = await mediator.Send(toRequest(list), cancellationToken);
            if (result.Value is not { Successful: true })
                failures.Add(describedAs);
        }
    }

    /// <summary>
    /// Every resort tax on the itinerary, wherever it is entered.
    ///
    /// The editor collects taxes against a hotel stay, so they arrive on an accommodation. A package
    /// keeps its own taxes but the Web maps them onto the package's nested accommodation, so both end up
    /// in the same place and are read the same way.
    ///
    /// Nested items are flattened, which the itinerary line writes above deliberately do not do — they
    /// read only the top level. That is a known gap for the lines themselves; there is no reason to
    /// reproduce it here and lose a package's tax as well as its lines.
    /// </summary>
    private static Tax[] ResortTaxesIn(IEnumerable<ItineraryItemDto> items) =>
        Flatten(items)
            .SelectMany(item => item switch
            {
                AccommodationDto accommodation => accommodation.Taxes ?? [],
                PackageDto { Accommodation: not null } package => package.Accommodation.Taxes ?? [],
                _ => []
            })
            .Select(tax => tax.MapToDomain())
            .ToArray();

    /// <summary>Items with the contents of any group folded in alongside them.</summary>
    private static IEnumerable<ItineraryItemDto> Flatten(IEnumerable<ItineraryItemDto> items) =>
        (items ?? []).SelectMany(item => item is GroupDto { Items: not null } group
            ? new[] { item }.Concat(Flatten(group.Items))
            : [item]);
}

public class AddItineraryToBookingResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    /// <summary>
    /// The item types that did not go on, named as an agent would read them. The file keeps whatever did,
    /// so this is what is missing from it rather than a reason to try the whole thing again.
    /// </summary>
    public string[] FailedItemTypes { get; set; }

    private AddItineraryToBookingResponse(bool successful, string[] failureReasons, string[] failedItemTypes)
    {
        Successful = successful;
        FailureReasons = failureReasons;
        FailedItemTypes = failedItemTypes;
    }

    public static AddItineraryToBookingResponse CreateSuccess() =>
        new AddItineraryToBookingResponse(true, [], []);

    /// <summary>Some types went on and some did not. Not a success, and not worth repeating wholesale.</summary>
    public static AddItineraryToBookingResponse CreatePartialSuccess(string[] failedItemTypes) =>
        new AddItineraryToBookingResponse(
            false,
            [$"These parts of the itinerary could not be added to the booking: {string.Join(", ", failedItemTypes)}."],
            failedItemTypes);

    public static AddItineraryToBookingResponse CreateFailure(string[] reasons) =>
        new AddItineraryToBookingResponse(false, reasons, []);

    public static AddItineraryToBookingResponse CreateFailure(string reason) =>
        new AddItineraryToBookingResponse(false, [reason], []);

    public static AddItineraryToBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class AddItineraryToBookingRequest : IRequest<Result<AddItineraryToBookingResponse>>
{
    public string FileNumber { get; set; }

    /// <summary>The agent the booking is made under. Recorded against each resort tax, as the cost lines do.</summary>
    public string Initials { get; set; }

    /// <summary>
    /// The itinerary as the Domain holds it. An empty itinerary is accepted and does nothing — a trip with
    /// no lines on it is a thing that happens, not a mistake to refuse.
    /// </summary>
    public ItineraryItemDto[] Itinerary { get; set; }
}

public class AddItineraryToBookingRequestValidator : AbstractValidator<AddItineraryToBookingRequest>
{
    public AddItineraryToBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before an itinerary can be added to it.");
    }
}
