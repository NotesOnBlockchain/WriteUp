namespace WriteUpProject.ViewModels.Pages
{
    public record OutputFormValidation(
        string? ChangeAddressError,
        string? FeeRateError,
        string? FeeRateWarning,
        string MessageByteCount,
        string? MessageError,
        string? NextStepHint,
        bool CanContinue);
}
