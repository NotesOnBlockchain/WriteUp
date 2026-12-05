using Avalonia.Controls;
using Avalonia.Platform.Storage;
using NBitcoin;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace WriteUpProject.Services
{
    public class DialogService
    {
        private readonly IStorageProvider _storageProvider;

        public DialogService(IStorageProvider storageProvider)
        {
            _storageProvider = storageProvider;
        }

        private FilePickerFileType Psbt { get; } = new("PSBT files")
        {
            Patterns = new[] { "*.psbt" },
            MimeTypes = new[] { "*/*" }
        };

        public async Task<PsbtExportResult> ExportTransactionAsBinary(PSBT transaction)
        {
            var psbtFileExtension = "psbt";
            var SaveDialogTitle = "Export transaction";

            IStorageProvider storageProvider = _storageProvider ?? throw new NullReferenceException("Main Window not set correctly.");

            var file = await SaveFileAsync(SaveDialogTitle, [psbtFileExtension], storageProvider, "MessageForTheBlockchain");

            if (file is null)
            {
                return new PsbtExportResult(PsbtExportStatus.Cancelled);
            }

            string? filePath = file.TryGetLocalPath();

            if (string.IsNullOrWhiteSpace(filePath))
            {
                return new PsbtExportResult(PsbtExportStatus.NotALocalFile);
            }

            var ext = Path.GetExtension(filePath);
            if (string.IsNullOrWhiteSpace(ext))
            {
                filePath = $"{filePath}.{psbtFileExtension}";

                // The dialog's overwrite prompt only covered the name without the extension.
                if (File.Exists(filePath))
                {
                    return new PsbtExportResult(PsbtExportStatus.WouldOverwriteExistingFile, Path.GetFileName(filePath));
                }
            }

            await WriteFileAtomicallyAsync(filePath, transaction.ToBytes());

            return new PsbtExportResult(PsbtExportStatus.Saved, Path.GetFileName(filePath));
        }

        private static async Task WriteFileAtomicallyAsync(string filePath, byte[] content)
        {
            string directory = Path.GetDirectoryName(filePath) ?? throw new IOException("The file has no parent folder.");
            string temporaryPath = Path.Combine(directory, $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

            try
            {
                await using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, FileOptions.WriteThrough))
                {
                    await stream.WriteAsync(content);
                }

                File.Move(temporaryPath, filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        public async Task<IStorageFile?> SaveFileAsync(string title, string[] filterExtTypes, IStorageProvider storageProvider, string? initialFileName = null, string? directory = null)
        {
            if (storageProvider is null)
            {
                return null;
            }

            var suggestedStartLocation = await GetSuggestedStartLocationAsync(directory, storageProvider);

            return await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                FileTypeChoices = [Psbt],
                SuggestedFileName = initialFileName,
                DefaultExtension = filterExtTypes.FirstOrDefault(),
                SuggestedStartLocation = suggestedStartLocation,
                ShowOverwritePrompt = true
            });
        }

        private async Task<IStorageFolder?> GetSuggestedStartLocationAsync(string? directory, IStorageProvider storageProvider)
        {
            if (directory is not null)
            {
                return await storageProvider.TryGetFolderFromPathAsync(directory);
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                return await storageProvider.TryGetFolderFromPathAsync(Path.Combine("/media", Environment.UserName));
            }

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                return await storageProvider.TryGetFolderFromPathAsync(Environment.GetFolderPath(Environment.SpecialFolder.Personal));
            }

            return null;
        }

    }
}
