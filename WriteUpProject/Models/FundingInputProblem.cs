namespace WriteUpProject.Models
{
    public record FundingInputProblem(FundingInputField Field, string Message, bool IsUnsupported = false);
}
