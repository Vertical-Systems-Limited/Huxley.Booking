using FluentValidation;
using FluentValidation.Results;
using Huxley.Booking.Core.AnalysisCodes.Contracts;
using Huxley.Booking.Core.AnalysisCodes.Data;
using Huxley.Core;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Huxley.Booking.Core.AnalysisCodes.Queries;

/// <summary>
/// The sub-tertiary codes under one tertiary code. Separate from <see cref="GetAnalysisCodes"/> because
/// the list only exists once a tertiary code has been chosen.
/// </summary>
public class GetSubTertiaryCodes(
    ILogger<GetSubTertiaryCodes> logger,
    IValidator<GetSubTertiaryCodesRequest> validator,
    IAnalysisCodeRepository analysisCodeRepository
    )
    : IRequestHandler<GetSubTertiaryCodesRequest, Result<GetSubTertiaryCodesResponse>>
{
    public async Task<Result<GetSubTertiaryCodesResponse>> Handle(GetSubTertiaryCodesRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return GetSubTertiaryCodesResponse.CreateFailure(validation.Errors.ToArray());

        try
        {
            var codes = await analysisCodeRepository.GetSubTertiaryCodes(request.TertiaryCode);
            return GetSubTertiaryCodesResponse.CreateSuccess(codes.ToArray());
        }
        catch (Exception e)
        {
            logger.LogError(e, "GetSubTertiaryCodes failed for tertiary code {TertiaryCode}", request.TertiaryCode);
            return GetSubTertiaryCodesResponse.CreateFailure(
                "The sub-tertiary codes could not be loaded. Please try again in a moment.");
        }
    }
}

public class GetSubTertiaryCodesResponse
{
    public AnalysisCodeViewDto[] SubTertiaryCodes { get; set; } = [];
    public bool Successful { get; set; }
    public string[] FailureReasons { get; set; } = [];

    public static GetSubTertiaryCodesResponse CreateSuccess(AnalysisCodeViewDto[] codes) =>
        new() { SubTertiaryCodes = codes, Successful = true };

    public static GetSubTertiaryCodesResponse CreateFailure(params string[] reasons) =>
        new() { Successful = false, FailureReasons = reasons };

    public static GetSubTertiaryCodesResponse CreateFailure(ValidationFailure[] validationFailures) =>
        CreateFailure(validationFailures.Select(e => e.ErrorMessage).ToArray());
}

public class GetSubTertiaryCodesRequest : IRequest<Result<GetSubTertiaryCodesResponse>>
{
    public string TertiaryCode { get; set; } = "";
}

public class GetSubTertiaryCodesRequestValidator : AbstractValidator<GetSubTertiaryCodesRequest>
{
    public GetSubTertiaryCodesRequestValidator()
    {
        RuleFor(r => r.TertiaryCode)
            .NotEmpty()
            .WithMessage("Choose a tertiary code before its sub-tertiary codes can be listed.");
    }
}
