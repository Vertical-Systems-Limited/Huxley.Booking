using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Booking.Core.Bookings.Data;
using Huxley.Booking.Core.Costs.Data;
using Huxley.Booking.Core.Itinerary;
using Huxley.Booking.Core.Itinerary.Accommodations.Queries;
using Huxley.Booking.Core.Itinerary.CarHires.Queries;
using Huxley.Booking.Core.Itinerary.Cruises.Queries;
using Huxley.Booking.Core.Itinerary.ExtraNotes.Queries;
using Huxley.Booking.Core.Itinerary.Flights.Queries;
using Huxley.Booking.Core.Itinerary.Rails.Queries;
using Huxley.Booking.Core.Itinerary.Transfers.Queries;
using Huxley.Booking.Core.Itinerary.Transports.Queries;
using Huxley.Booking.Core.Passengers.Data;
using Huxley.Itinerary.Domain.Accommodations.Contracts;
using Huxley.Itinerary.Domain.CarHires.Contracts;
using Huxley.Itinerary.Domain.Cruises.Contracts;
using Huxley.Itinerary.Domain.ExtraNotes.Contracts;
using Huxley.Itinerary.Domain.Flights.Contracts;
using Huxley.Itinerary.Domain.Rails.Contracts;
using Huxley.Itinerary.Domain.Transfers.Contracts;
using Huxley.Itinerary.Domain.Transports.Contracts;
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

        try
        {
            // insert the booking first
            var newFileNumber = await bookingRepository.InsertBooking(request.Booking);
            // insert the costs
            await costRepository.InsertCosts(request.Booking, newFileNumber);
            // insert the passengers
            await passengerRepository.InsertPassengers(request.Booking, newFileNumber);
            // insert the itinerary
            var itineraryFailures = await InsertItinerary(request.Booking, newFileNumber, cancellationToken);
            // return
            return itineraryFailures.Length == 0
                ? CreateBookingResponse.CreateSuccess(newFileNumber)
                : CreateBookingResponse.CreatePartialSuccess(newFileNumber, itineraryFailures);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed Creating Booking");
            return CreateBookingResponse.CreateFailure(e);
        }
    }

    /// <summary>
    /// Writes the itinerary lines, one item type at a time. The booking file already exists by this
    /// point, so a failure here cannot be undone — each type is attempted and the ones that failed are
    /// named, rather than abandoning the rest and leaving an emptier file than necessary.
    /// </summary>
    private async Task<string[]> InsertItinerary(CreateBookingDto booking, string fileNumber, CancellationToken cancellationToken)
    {
        var items = booking.Itinerary ?? [];
        if (items.Length == 0)
            return [];

        var failures = new List<string>();

        await Write(items.OfType<AccommodationDto>().Select(d => d.ToDomain()).ToArray(), "accommodation",
            list => new InsertAccommodationForBookingRequest { FileNumber = fileNumber, Accommodations = list });

        await Write(items.OfType<FlightDto>().Select(d => d.ToDomain()).ToArray(), "flights",
            list => new InsertFlightForBookingRequest { FileNumber = fileNumber, Flights = list });

        await Write(items.OfType<TransferDto>().Select(d => d.ToDomain()).ToArray(), "transfers",
            list => new InsertTransferForBookingRequest { FileNumber = fileNumber, Transfers = list });

        await Write(items.OfType<CarHireDto>().Select(d => d.ToDomain()).ToArray(), "car hire",
            list => new InsertCarHireForBookingRequest { FileNumber = fileNumber, CarHires = list });

        await Write(items.OfType<TransportDto>().Select(d => d.ToDomain()).ToArray(), "crossings",
            list => new InsertTransportForBookingRequest { FileNumber = fileNumber, Transports = list });

        await Write(items.OfType<RailDto>().Select(d => d.ToDomain()).ToArray(), "rail journeys",
            list => new InsertRailForBookingRequest { FileNumber = fileNumber, Rails = list });

        await Write(items.OfType<CruiseDto>().Select(d => d.ToDomain()).ToArray(), "cruise",
            list => new InsertCruiseForBookingRequest { FileNumber = fileNumber, Cruises = list });

        await Write(items.OfType<ExtraNoteDto>().Select(d => d.ToDomain()).ToArray(), "extra notes",
            list => new InsertExtraNoteForBookingRequest { FileNumber = fileNumber, ExtraNotes = list });

        return failures.ToArray();

        async Task Write<TDomain, TResponse>(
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