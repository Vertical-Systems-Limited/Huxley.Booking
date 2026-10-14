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

        try
        {
            await costRepository.InsertCosts(request.Booking, newFileNumber);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed adding the costs to booking {FileNumber}", newFileNumber);
            failures.Add("costs");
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

        return failures.Count == 0
            ? CreateBookingResponse.CreateSuccess(newFileNumber)
            : CreateBookingResponse.CreatePartialSuccess(newFileNumber, failures.ToArray());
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