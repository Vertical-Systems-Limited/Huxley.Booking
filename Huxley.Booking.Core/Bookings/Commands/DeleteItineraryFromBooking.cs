using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Accommodations.Data;
using Huxley.Booking.Core.Itinerary.CarHires.Data;
using Huxley.Booking.Core.Itinerary.Cruises.CruiseDetails.Data;
using Huxley.Booking.Core.Itinerary.Cruises.CruiseItineraries.Data;
using Huxley.Booking.Core.Itinerary.Excursions.Data;
using Huxley.Booking.Core.Itinerary.ExtraNotes.Data;
using Huxley.Booking.Core.Itinerary.Flights.Data;
using Huxley.Booking.Core.Itinerary.Rails.Data;
using Huxley.Booking.Core.Itinerary.ResortTaxes.Data;
using Huxley.Booking.Core.Itinerary.Transfers.Data;
using Huxley.Booking.Core.Itinerary.Transports.Data;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Bookings.Commands;

/// <summary>
/// Takes a booking's itinerary lines off its TARSC file, leaving the file itself alone.
///
/// The booking, its passengers and its costs are untouched — in TARSC the costs are not tied to the
/// itinerary, so clearing the lines does not disturb what the booking is worth.
///
/// Resort tax goes too, which is the one thing here TARSC does not keep among the itinerary: it lives
/// under Add &gt; Resort Tax on the booking. It comes off anyway because it comes from the itinerary —
/// the taxes are entered against a hotel stay or any other item — so leaving it would mean a re-sync
/// added the current taxes on top of the old ones and the booking collected another tax with every edit.
///
/// It deletes only what can be added back (<see cref="AddItineraryToBooking"/>). Parking, restaurants,
/// ferries read as their own type and surface sectors can be read from TARSC but not written by this
/// service, so removing them would lose them for good with no way to restore them.
///
/// Excursions used to be on that list, and were never cleared. They are cleared now because the editor's
/// extras are written as excursions — and anything added on a re-sync without also being cleared ends up
/// on the file again with every edit. The usual consequence of clearing applies: an excursion typed
/// straight into TARSC goes on the next re-sync, as an accommodation typed straight into TARSC always has.
///
/// Each type is attempted whatever the ones before it did, and the ones that failed are named. A file left
/// half cleared is visible and fixable; one abandoned halfway through is neither.
/// </summary>
public class DeleteItineraryFromBooking(
    ILogger<DeleteItineraryFromBooking> logger,
    IValidator<DeleteItineraryFromBookingRequest> validator,
    IAccommodationRepository accommodations,
    IFlightRepository flights,
    ITransferRepository transfers,
    ICarHireRepository carHires,
    ITransportRepository transports,
    IRailRepository rails,
    ICruiseDetailsRepository cruiseDetails,
    ICruiseItineraryRepository cruiseItineraries,
    IExcursionRepository excursions,
    IExtraNoteRepository extraNotes,
    IResortTaxRepository resortTaxes
    )
    : IRequestHandler<DeleteItineraryFromBookingRequest, Result<DeleteItineraryFromBookingResponse>>
{
    public async Task<Result<DeleteItineraryFromBookingResponse>> Handle(DeleteItineraryFromBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return DeleteItineraryFromBookingResponse.CreateFailure(validation.Errors.ToArray());

        var file = request.FileNumber;
        var failures = new List<string>();
        var deleted = 0;

        // Ordered as the add is, so the two read as one operation when they run back to back.
        deleted += await Remove("accommodation", () => accommodations.DeleteAccommodations(file));
        deleted += await Remove("flights", () => flights.DeleteFlights(file));
        deleted += await Remove("transfers", () => transfers.DeleteTransfers(file));
        deleted += await Remove("car hire", () => carHires.DeleteCarHires(file));
        deleted += await Remove("crossings", () => transports.DeleteTransports(file));
        deleted += await Remove("rail journeys", () => rails.DeleteRails(file));
        deleted += await Remove("cruise", () => cruiseDetails.DeleteCruiseDetails(file));
        deleted += await Remove("cruise itinerary", () => cruiseItineraries.DeleteCruiseItineraries(file));

        // The empty legacy cruise lines earlier saves left behind, before Booking sent a ship status. A tidy-up,
        // not part of clearing the itinerary, so it cannot fail the clear: if it fails, the file is no worse
        // than it was, and a failure here would stop the itinerary being written at all.
        deleted += await TidyUp("empty legacy cruise lines",
            () => cruiseItineraries.DeleteEmptyLegacyCruiseItineraries(file));

        deleted += await Remove("extras", () => excursions.DeleteExcursions(file));
        deleted += await Remove("extra notes", () => extraNotes.DeleteExtraNotes(file));

        // Removed with the itinerary even though TARSC keeps it elsewhere, because it comes from the
        // itinerary: the taxes are entered against a hotel stay or any other item. Leaving them would mean
        // a re-sync added the current ones on top of the previous ones and the booking collected a tax per edit.
        deleted += await Remove("resort tax", () => resortTaxes.DeleteResortTaxes(file));

        return failures.Count == 0
            ? DeleteItineraryFromBookingResponse.CreateSuccess(deleted)
            : DeleteItineraryFromBookingResponse.CreatePartialSuccess(deleted, failures.ToArray());

        async Task<int> Remove(string describedAs, Func<Task<int>> delete)
        {
            try
            {
                return await delete();
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed removing the {ItemType} itinerary from booking {FileNumber}",
                    describedAs, file);
                failures.Add(describedAs);
                return 0;
            }
        }

        // As Remove, except that a failure is only logged: the itinerary still counts as cleared.
        async Task<int> TidyUp(string describedAs, Func<Task<int>> delete)
        {
            try
            {
                var removed = await delete();
                if (removed > 0)
                    logger.LogInformation("Took {Count} {ItemType} off booking {FileNumber}", removed, describedAs, file);
                return removed;
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "Could not take the {ItemType} off booking {FileNumber}; the itinerary was cleared anyway",
                    describedAs, file);
                return 0;
            }
        }
    }
}

public class DeleteItineraryFromBookingResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    /// <summary>How many lines came off, across every type. Zero on a file that had no itinerary.</summary>
    public int LinesDeleted { get; set; }

    /// <summary>The item types that would not come off, named as an agent would read them.</summary>
    public string[] FailedItemTypes { get; set; }

    private DeleteItineraryFromBookingResponse(bool successful, string[] failureReasons, int linesDeleted, string[] failedItemTypes)
    {
        Successful = successful;
        FailureReasons = failureReasons;
        LinesDeleted = linesDeleted;
        FailedItemTypes = failedItemTypes;
    }

    public static DeleteItineraryFromBookingResponse CreateSuccess(int linesDeleted) =>
        new DeleteItineraryFromBookingResponse(true, [], linesDeleted, []);

    /// <summary>
    /// Some types came off and some would not. Said as a failure, because a caller about to add a fresh
    /// itinerary needs to know the file still holds some of the old one.
    /// </summary>
    public static DeleteItineraryFromBookingResponse CreatePartialSuccess(int linesDeleted, string[] failedItemTypes) =>
        new DeleteItineraryFromBookingResponse(
            false,
            [$"These parts of the itinerary could not be removed from the booking: {string.Join(", ", failedItemTypes)}."],
            linesDeleted,
            failedItemTypes);

    public static DeleteItineraryFromBookingResponse CreateFailure(string[] reasons) =>
        new DeleteItineraryFromBookingResponse(false, reasons, 0, []);

    public static DeleteItineraryFromBookingResponse CreateFailure(string reason) =>
        new DeleteItineraryFromBookingResponse(false, [reason], 0, []);

    public static DeleteItineraryFromBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class DeleteItineraryFromBookingRequest : IRequest<Result<DeleteItineraryFromBookingResponse>>
{
    public string FileNumber { get; set; }
}

public class DeleteItineraryFromBookingRequestValidator : AbstractValidator<DeleteItineraryFromBookingRequest>
{
    public DeleteItineraryFromBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its itinerary can be removed.");
    }
}
