using System.Globalization;
using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Booking.Core.Bookings.Data;
using Huxley.Booking.Core.Costs.Data;
using Huxley.Booking.Core.Passengers.Data;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Bookings.Commands;

public class CreateBooking(
    ILogger<CreateBooking> logger,
    IValidator<CreateBookingRequest> validator,
    IBookingRepository bookingRepository,
    ICostRepository costRepository,
    IPassengerRepository passengerRepository,
    IMediator mediator
    )
    : IRequestHandler<CreateBookingRequest, Result<CreateBookingResponse>>
{
    public async Task<Result<CreateBookingResponse>> Handle(CreateBookingRequest request, CancellationToken cancellationToken)
    {
        // validate - validator
        //
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return CreateBookingResponse.CreateFailure(validation.Errors.ToArray());

        // The booking file comes first and on its own. Until it exists there is nothing in TARSC, so a
        // failure here is the only one a caller may safely retry — and the only one with no file number.
        string newFileNumber;
        try
        {
            newFileNumber = await bookingRepository.InsertBooking(request.Booking);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed creating the booking file");
            return CreateBookingResponse.CreateFailure(e);
        }

        // Past this point a real booking exists in TARSC, and every answer has to carry its number.
        //
        // TARSC is a cserver that locks files, so it is taken down for backup overnight — and a handoff in
        // flight when it goes gets its file created and then loses the rest. Dropping the number here would
        // leave a booking with no costs that nobody can find, and a caller who is told it failed will
        // rightly try again and make a second one. So each step is attempted, what failed is named, and the
        // number always comes back.
        var failures = new List<string>();

        var costsAdded = false;
        try
        {
            await costRepository.InsertCosts(request.Booking, newFileNumber);
            costsAdded = true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed adding the costs to booking {FileNumber}", newFileNumber);
            failures.Add("costs");
        }

        // What TARSC itself does after costs go on: payments to the suppliers, then the balance due date.
        // Only after costs that went on — the web service never reaches them when adding the costs fails —
        // and reported on their own, so a booking whose costs are there but whose supplier payments are not
        // says exactly that.
        if (costsAdded)
        {
            try
            {
                await costRepository.RunCostHousekeeping(newFileNumber);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed the cost housekeeping on booking {FileNumber}", newFileNumber);
                failures.Add("supplier payments");
            }
        }

        try
        {
            await passengerRepository.InsertPassengers(request.Booking, newFileNumber);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed adding the passengers to booking {FileNumber}", newFileNumber);
            failures.Add("passengers");
        }

        try
        {
            // The same path a re-sync uses. Adding an itinerary to a file is one operation whether the
            // file was made a moment ago or a month ago, so there is only one implementation of it.
            var added = await mediator.Send(new AddItineraryToBookingRequest
            {
                FileNumber = newFileNumber,
                Itinerary = request.Booking.Itinerary ?? [],
                Initials = request.Booking.AgentInitials ?? ""
            }, cancellationToken);

            failures.AddRange(added.Value?.FailedItemTypes ?? ["itinerary"]);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed adding the itinerary to booking {FileNumber}", newFileNumber);
            failures.Add("itinerary");
        }

        // After the file exists, because TARSC sets each one by its own call against the booking. Both
        // are attempted whatever the other does: a missing date is a gap in the audit trail, not a reason
        // to report a booking that exists as a failure.
        await SetDpaDate(1, request.Booking.DpaDate1, newFileNumber, failures);
        await SetDpaDate(2, request.Booking.DpaDate2, newFileNumber, failures);

        // The List Amends note, where the caller sent one — the CRM handoff's says which quote, customer and
        // brand the booking came from. Last, and reported on its own if it fails: everything that matters to
        // the booking itself is already on the file by now.
        if (!string.IsNullOrWhiteSpace(request.Booking.AmendmentNote))
        {
            try
            {
                await bookingRepository.AddAmendmentNote(newFileNumber, request.Booking.AgentInitials, request.Booking.AmendmentNote);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed adding the List Amends note to booking {FileNumber}", newFileNumber);
                failures.Add("list amends note");
            }
        }

        return failures.Count == 0
            ? CreateBookingResponse.CreateSuccess(newFileNumber)
            : CreateBookingResponse.CreatePartialSuccess(newFileNumber, failures.ToArray());
    }

    /// <summary>
    /// Records when one consent was last asked, where the caller knows.
    ///
    /// A blank date is skipped rather than sent: a consent nobody has ever asked has no date, and TARSC
    /// would read an empty one as the year zero.
    /// </summary>
    private async Task SetDpaDate(int questionNumber, string? date, string fileNumber, List<string> failures)
    {
        if (string.IsNullOrWhiteSpace(date))
            return;

        if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var askedAt))
        {
            logger.LogWarning("Could not read the DPA date {Date} for question {QuestionNumber} on " +
                              "booking {FileNumber}, so it was not recorded", date, questionNumber, fileNumber);
            failures.Add($"marketing consent date {questionNumber}");
            return;
        }

        try
        {
            await bookingRepository.UpdateDpaDate(fileNumber, questionNumber, askedAt);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed recording DPA date {QuestionNumber} on booking {FileNumber}",
                questionNumber, fileNumber);
            failures.Add($"marketing consent date {questionNumber}");
        }
    }
}

public class CreateBookingResponse
{
    public string FileNumber { get; set; }
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private CreateBookingResponse(bool successful, string[] failureReasons, string fileNumber)
    {
        Successful = successful;
        FailureReasons = failureReasons;
        FileNumber = fileNumber;
    }

    public static CreateBookingResponse CreateSuccess(string fileNumber) =>
        new CreateBookingResponse(true, [], fileNumber);

    /// <summary>
    /// The booking file was created but part of the itinerary did not reach it. The file number is real
    /// and must be given back, or the caller will have no way to find the booking that now exists.
    /// </summary>
    public static CreateBookingResponse CreatePartialSuccess(string fileNumber, string[] itineraryTypesThatFailed) =>
        new CreateBookingResponse(true, [
            $"The booking was created, but its {string.Join(" and ", itineraryTypesThatFailed)} could not be added to it."
        ], fileNumber);

    public static CreateBookingResponse CreateFailure(string[] reasons) =>
        new CreateBookingResponse(false, reasons, null);

    public static CreateBookingResponse CreateFailure(string reason) =>
        new CreateBookingResponse(false, [reason], null);

    public static CreateBookingResponse CreateFailure(Exception ex) =>
        CreateFailure(ex.Message);

    public static CreateBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());

}

public class CreateBookingRequest : IRequest<Result<CreateBookingResponse>>
{
    public CreateBookingDto Booking { get; set; }
}

public class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
}