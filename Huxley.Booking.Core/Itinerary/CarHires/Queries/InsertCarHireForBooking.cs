using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.CarHires.Data;
using Huxley.Itinerary.Domain.CarHires;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.CarHires.Queries;

public class InsertCarHireForBooking(
    ILogger<InsertCarHireForBooking> logger,
    IValidator<InsertCarHireForBookingRequest> validator,
    ICarHireRepository repository
    )
    : IRequestHandler<InsertCarHireForBookingRequest, Result<InsertCarHireForBookingResponse>>
{
    public async Task<Result<InsertCarHireForBookingResponse>> Handle(InsertCarHireForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertCarHireForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertCarHires(request.CarHires ?? [], request.FileNumber);
            return InsertCarHireForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting car hire for booking with file number {FileNo}", request.FileNumber);
            return InsertCarHireForBookingResponse.CreateFailure(
                "We could not add the car hire to this booking. Please try again in a moment.");
        }
    }
}

public class InsertCarHireForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertCarHireForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertCarHireForBookingResponse CreateSuccess() =>
        new InsertCarHireForBookingResponse(true, []);

    public static InsertCarHireForBookingResponse CreateFailure(string[] reasons) =>
        new InsertCarHireForBookingResponse(false, reasons);

    public static InsertCarHireForBookingResponse CreateFailure(string reason) =>
        new InsertCarHireForBookingResponse(false, [reason]);

    public static InsertCarHireForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertCarHireForBookingRequest : IRequest<Result<InsertCarHireForBookingResponse>>
{
    public string FileNumber { get; set; }
    public CarHire[] CarHires { get; set; }
}

public class InsertCarHireForBookingRequestValidator : AbstractValidator<InsertCarHireForBookingRequest>
{
    public InsertCarHireForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its car hire can be added.");
    }
}
