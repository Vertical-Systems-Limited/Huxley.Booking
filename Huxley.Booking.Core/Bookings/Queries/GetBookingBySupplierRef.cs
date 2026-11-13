using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.Bookings.Contracts;
using Huxley.Booking.Core.Bookings.Data;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.Bookings.Queries;

public class GetBookingBySupplierRef(
    ILogger<GetBookingBySupplierRef> logger,
    IValidator<GetBookingBySupplierRefRequest> validator,
    IBookingRepository bookingRepository
    )
    : IRequestHandler<GetBookingBySupplierRefRequest, Result<GetBookingBySupplierRefResponse>>
{
    public async Task<Result<GetBookingBySupplierRefResponse>> Handle(GetBookingBySupplierRefRequest request, CancellationToken cancellationToken)
    {
        // validate - validator
        //
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return GetBookingBySupplierRefResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            var findResult = await bookingRepository.GetFileNoBySupplierRef(
                supplierCode: request.SupplierCode,
                supplierRef: request.SupplierRef);

            // return
            return GetBookingBySupplierRefResponse.CreateSuccess(findResult);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed Getting Booking By Supplier Ref");
            return GetBookingBySupplierRefResponse.CreateFailure(e);
        }
    }
}

public class GetBookingBySupplierRefResponse
{
    public FindFileBySupplierRefDto Lookup { get; set; }
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; }

    private GetBookingBySupplierRefResponse(bool successful, string[] failureReasons, FindFileBySupplierRefDto lookup)
    {
        Successful = successful;
        FailureReasons = failureReasons;
        Lookup = lookup;
    }

    public static GetBookingBySupplierRefResponse CreateSuccess(FindFileBySupplierRefDto dto) =>
        new GetBookingBySupplierRefResponse(true, [], dto);

    public static GetBookingBySupplierRefResponse CreateFailure(string[] reasons) =>
        new GetBookingBySupplierRefResponse(false, reasons, FindFileBySupplierRefDto.CreateNotFound());

    public static GetBookingBySupplierRefResponse CreateFailure(string reason) =>
        new GetBookingBySupplierRefResponse(false, [reason], FindFileBySupplierRefDto.CreateNotFound());

    public static GetBookingBySupplierRefResponse CreateFailure(Exception ex) =>
        CreateFailure(ex.Message);

    public static GetBookingBySupplierRefResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());

}

public class GetBookingBySupplierRefRequest : IRequest<Result<GetBookingBySupplierRefResponse>>
{
    public string SupplierRef { get; set; }
    public string SupplierCode { get; set; }
}

public class GetBookingBySupplierRefRequestValidator : AbstractValidator<GetBookingBySupplierRefRequest>
{
    public GetBookingBySupplierRefRequestValidator()
    {
        RuleFor(x => x.SupplierRef).NotEmpty().WithMessage("SupplierRef is required");
        RuleFor(x => x.SupplierCode).NotEmpty().WithMessage("SupplierCode is required");
    }
}