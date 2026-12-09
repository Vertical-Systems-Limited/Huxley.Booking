using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary;
using Huxley.Booking.Core.Itinerary.Accommodations.Queries;
using Huxley.Booking.Core.Itinerary.CarHires.Queries;
using Huxley.Booking.Core.Itinerary.Cruises.Queries;
using Huxley.Booking.Core.Itinerary.Excursions.Queries;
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
using Huxley.Itinerary.Domain.Extras.Contracts;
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

        // Not the top-level array: groups and packages have to be opened up first, or a trip sold as
        // either one reaches TARSC as nothing at all. See LinesIn.
        var lines = LinesIn(items);

        await WriteType(lines.OfType<AccommodationDto>().Select(d => d.ToDomain()).ToArray(), "accommodation",
            list => new InsertAccommodationForBookingRequest { FileNumber = fileNumber, Accommodations = list });

        await WriteType(lines.OfType<FlightDto>().Select(d => d.ToDomain()).ToArray(), "flights",
            list => new InsertFlightForBookingRequest { FileNumber = fileNumber, Flights = list });

        await WriteType(lines.OfType<TransferDto>().Select(d => d.ToDomain()).ToArray(), "transfers",
            list => new InsertTransferForBookingRequest { FileNumber = fileNumber, Transfers = list });

        await WriteType(lines.OfType<CarHireDto>().Select(d => d.ToDomain()).ToArray(), "car hire",
            list => new InsertCarHireForBookingRequest { FileNumber = fileNumber, CarHires = list });

        // Ferries, channel crossings and the deprecated Transport item are all one thing to TARSC: a
        // transport leg. TransportLegs gathers them so their TransportIds are numbered once, together.
        await WriteType(TransportLegs.From(lines), "crossings",
            list => new InsertTransportForBookingRequest { FileNumber = fileNumber, Transports = list });

        await WriteType(lines.OfType<RailDto>().Select(d => d.ToDomain()).ToArray(), "rail journeys",
            list => new InsertRailForBookingRequest { FileNumber = fileNumber, Rails = list });

        await WriteType(lines.OfType<CruiseDto>().Select(d => d.ToDomain()).ToArray(), "cruise",
            list => new InsertCruiseForBookingRequest { FileNumber = fileNumber, Cruises = list });

        // The editor's extras. TARSC has no extra line of its own and files one as an excursion, as the
        // legacy CRM's export always did — see ExcursionRecordExtensions.MapFromExtras. Until this, extras
        // reached TARSC as nothing: the only write that looked like it covered them was the one below.
        await WriteType(lines.OfType<ExtraDto>().Select(d => d.ToDomain()).ToArray(), "extras",
            list => new InsertExtrasForBookingRequest { FileNumber = fileNumber, Extras = list });

        // Not the editor's extras, despite the name. ExtraNoteDto is a Domain type from Deprecating/ that
        // the current editor never produces, kept so an itinerary holding one still writes it.
        await WriteType(lines.OfType<ExtraNoteDto>().Select(d => d.ToDomain()).ToArray(), "extra notes",
            list => new InsertExtraNoteForBookingRequest { FileNumber = fileNumber, ExtraNotes = list });

        // Not an itinerary line: TARSC files resort tax under Add > Resort Tax on the booking. It travels
        // with the itinerary because that is where it is entered — against a hotel stay, or any other item
        // since the editor offered taxes on all of them — so it is sent here with the rest rather than
        // being a separate step a caller could forget. See TaxesIn.
        await WriteType(TaxesIn(items), "resort tax",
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
    /// Every tax on the itinerary, whichever item it is entered on, as TARSC's resort taxes.
    ///
    /// A hotel's resort tax is the one TARSC was built for, but since Domain 1.6.17 every item carries
    /// taxes, and the editor's "Taxes &amp; Charges" are on every box and on a group: a cruise's port
    /// charges, a misc line's local taxes. TARSC keeps one list of taxes per booking, with no description
    /// and nothing to say which line a tax belongs to, so they all go there. The legacy CRM did the same:
    /// its taxes were an item of their own on the quote, and its export sent every one as a resort tax.
    /// Until this, only a hotel's and a package's hotel's were sent, and every other tax was left off the
    /// booking without a word.
    ///
    /// Each item's own list is read once. A group's taxes are read as well as its members', and a
    /// package's as well as its hotel's, flight's and transfer's. The Web saves a package's taxes on its
    /// hotel and a box's on its first row only, so no tax is in two lists to be counted twice. This keeps
    /// its own traversal rather than reusing <see cref="LinesIn"/>, which replaces a package with its parts
    /// and so never sees the package itself.
    /// </summary>
    private static Tax[] TaxesIn(IEnumerable<ItineraryItemDto> items) =>
        Flatten(items)
            .SelectMany(item => item is PackageDto package
                ? new ItineraryItemDto[] { package, package.Accommodation, package.Flight, package.Transfer }
                : [item])
            .SelectMany(item => item?.Taxes ?? [])
            .Where(tax => tax is not null)
            .Select(tax => tax.MapToDomain())
            .ToArray();

    /// <summary>Items with the contents of any group folded in alongside them.</summary>
    private static IEnumerable<ItineraryItemDto> Flatten(IEnumerable<ItineraryItemDto> items) =>
        (items ?? []).SelectMany(item => item is GroupDto { Items: not null } group
            ? new[] { item }.Concat(Flatten(group.Items))
            : [item]);

    /// <summary>
    /// The items the itinerary line writes should consider: every item, with a group's contents folded in
    /// and a package replaced by the accommodation, flight and transfer it is made of.
    ///
    /// TARSC has no package of its own, so a package has to arrive as its parts. The legacy CRM's export
    /// reaches the same answer — its accommodation, flight and transfer itinerary mappings each read
    /// package.Accommodations, package.Flights and package.Transfers rather than the package as a whole.
    ///
    /// Until this existed the writes read only the top level, so a trip sold as a single package put
    /// nothing whatsoever on the file: every write selects by type, and a PackageDto is none of those
    /// types, so each one quietly matched nothing. A group had the same hole.
    ///
    /// Nothing is needed on the delete side: a package becomes accommodation, flight and transfer lines,
    /// and those three are already among the types <see cref="DeleteItineraryFromBooking"/> clears. A
    /// re-sync still ends up with one copy.
    /// </summary>
    private static ItineraryItemDto[] LinesIn(IEnumerable<ItineraryItemDto> items) =>
        (items ?? []).SelectMany(item => item switch
        {
            // The group is a way of showing items together, not a line of its own — only its contents.
            GroupDto group => LinesIn(group.Items ?? []),
            PackageDto package => PartsOf(package),
            _ => (IEnumerable<ItineraryItemDto>)[item]
        }).ToArray();

    /// <summary>
    /// A package's own accommodation, flight and transfer, each carrying the package's supplier,
    /// reference, cost code and notes wherever it has none of its own.
    ///
    /// The editor builds those parts with no base fields at all — a package holds its supplier and
    /// reference once, on itself. Handed over untouched, every line would reach TARSC with a blank
    /// PayeeCompany, because AccommodationRecord and the rest read it from the item's own Supplier. The
    /// legacy CRM does the same inheriting for the same reason.
    ///
    /// Only blanks are filled, so a part that does carry its own value keeps it — which is what happens
    /// once the package form starts collecting the transfer's pickup, dropoff and date.
    ///
    /// Amount is deliberately NOT copied down. A package's price is one price; putting it on all three
    /// parts would read as three times the money. What the customer pays travels as cost lines, which
    /// the handoff sends separately and keys on the itinerary's own positions.
    /// </summary>
    private static IEnumerable<ItineraryItemDto> PartsOf(PackageDto package)
    {
        ItineraryItemDto[] parts = [package.Accommodation, package.Flight, package.Transfer];

        foreach (var part in parts)
        {
            if (part is null)
                continue;

            part.Position = package.Position;
            part.Supplier = Inherited(part.Supplier, package.Supplier);
            part.Reference = Inherited(part.Reference, package.Reference);
            part.CostCode = Inherited(part.CostCode, package.CostCode);
            part.AgentNotes = Inherited(part.AgentNotes, package.AgentNotes);
            part.CustomerNotes = Inherited(part.CustomerNotes, package.CustomerNotes);
            part.Errata = Inherited(part.Errata, package.Errata);

            // A package's transfer only gets a date when the editor can work one out, and a part saved without
            // one reached TARSC dated 01/01/0001 — on every re-sync as well (Tracy's #111). The customer is met
            // on the day they check in, so that is the date; with neither, the line is left off rather than
            // put on the file with a date that cannot be right.
            if (part is TransferDto transfer && transfer.PickUpDateTime == default)
            {
                var checkIn = package.Accommodation?.CheckInDate ?? default;
                if (checkIn == default)
                    continue;

                transfer.PickUpDateTime = checkIn;
            }

            yield return part;
        }

        static string Inherited(string own, string fromPackage) =>
            string.IsNullOrWhiteSpace(own) ? fromPackage : own;
    }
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
