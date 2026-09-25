using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Itinerary.Transfers.Data;
using Huxley.Itinerary.Domain.Transfers;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Itinerary.Transfers.Queries;

public class InsertTransferForBooking(
    ILogger<InsertTransferForBooking> logger,
    IValidator<InsertTransferForBookingRequest> validator,
    ITransferRepository repository
    )
    : IRequestHandler<InsertTransferForBookingRequest, Result<InsertTransferForBookingResponse>>
{
    public async Task<Result<InsertTransferForBookingResponse>> Handle(InsertTransferForBookingRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return InsertTransferForBookingResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            await repository.InsertTransfers(request.Transfers ?? [], request.FileNumber);
            return InsertTransferForBookingResponse.CreateSuccess();
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed inserting transfers for booking with file number {FileNo}", request.FileNumber);
            return InsertTransferForBookingResponse.CreateFailure(
                "We could not add the transfers to this booking. Please try again in a moment.");
        }
    }
}

public class InsertTransferForBookingResponse : IInsertItineraryResponse
{
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private InsertTransferForBookingResponse(bool successful, string[] failureReasons)
    {
        Successful = successful;
        FailureReasons = failureReasons;
    }

    public static InsertTransferForBookingResponse CreateSuccess() =>
        new InsertTransferForBookingResponse(true, []);

    public static InsertTransferForBookingResponse CreateFailure(string[] reasons) =>
        new InsertTransferForBookingResponse(false, reasons);

    public static InsertTransferForBookingResponse CreateFailure(string reason) =>
        new InsertTransferForBookingResponse(false, [reason]);

    public static InsertTransferForBookingResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class InsertTransferForBookingRequest : IRequest<Result<InsertTransferForBookingResponse>>
{
    public string FileNumber { get; set; }
    public Transfer[] Transfers { get; set; }
}

public class InsertTransferForBookingRequestValidator : AbstractValidator<InsertTransferForBookingRequest>
{
    public InsertTransferForBookingRequestValidator()
    {
        RuleFor(r => r.FileNumber)
            .NotEmpty()
            .WithMessage("A booking file number is needed before its transfers can be added.");
    }
}
