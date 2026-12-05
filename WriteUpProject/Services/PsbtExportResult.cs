namespace WriteUpProject.Services
{
    public enum PsbtExportStatus
    {
        Saved,
        Cancelled,
        WouldOverwriteExistingFile,
        NotALocalFile,
    }

    public record PsbtExportResult(PsbtExportStatus Status, string? FileName = null);
}
