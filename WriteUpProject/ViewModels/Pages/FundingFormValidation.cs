namespace WriteUpProject.ViewModels.Pages
{
    public record FundingFormValidation(
        string? FundingTxHexError,
        string? VoutError,
        string? XpubError,
        string? DerivationPathError,
        string? FingerprintError,
        string? KeyOriginError,
        string? NextStepHint,
        bool CanContinue);
}
