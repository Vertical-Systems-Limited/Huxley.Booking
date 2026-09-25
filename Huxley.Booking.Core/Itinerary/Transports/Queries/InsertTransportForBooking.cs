using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Transports.Data;
using Huxley.Itinerary.Domain.Transports;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Transports.Queries;

public class InsertTransportForBooking(
    ILogger<InsertTransportForBooking> logger,
    IValidator<InsertTransportForBookingRequest> validator,
    ITransportRepository repository
    )
    : IRequestHandler<InsertTransportForBookingRequest, Result<InsertTransportForBookingResponse>>
{
    public async Task<Result<InsertTransportForBookingResponse>> Handle(InsertTransportForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertTransportForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertTransports(request.Transports ?? [], request.FileNumber);
            return InsertTransportForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting crossings for booking with file number {FileNo}", request.FileNumber);
            return InsertTransportForBookingResponse.CreateFailure(
                "We could not add the crossings to this booking. Please try again in a moment.");
        }
    }
}

public class InsertTransportForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertTransportForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertTransportForBookingResponse CreateSuccess() =>
        new InsertTransportForBookingResponse(true, []);

    public static InsertTransportForBookingResponse CreateFailure(string[] reasons) =>
        new InsertTransportForBookingResponse(false, reasons);

    public static InsertTransportForBookingResponse CreateFailure(string reason) =>
        new InsertTransportForBookingResponse(false, [reason]);

    public static InsertTransportForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertTransportForBookingRequest : IRequest<Result<InsertTransportForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Transport[] Transports { get; set; }
}

public class InsertTransportForBookingRequestValidator : AbstractValidator<InsertTransportForBookingRequest>
{
    public InsertTransportForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its crossings can be added.");
    }
}
