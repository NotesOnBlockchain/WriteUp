using Avalonia.Platform.Storage;
using NBitcoin;
using System.Reactive.Linq;
using System.Text;
using System.Windows.Input;
using WriteUpProject.Crypto;
using WriteUpProject.Models;
using WriteUpProject.Navigation;
using WriteUpProject.Services;
using WriteUpProject.ViewModels;
using WriteUpProject.ViewModels.Pages;

namespace WriteUpProject.Tests
{
    public class PageViewModelTest
    {
        // Funding tx with 2 outputs; output 1 pays to the P2WPKH key at m/84'/1'/0'/0/0 of the "abandon ... about" mnemonic.
        private const string FundingTxHex = "02000000000101639956e90940f67c2ba35907f3455fa5ed897bb43acc2c5f0f9386edddf4b7d80000000000fdffffff02b2118594000000001600148aa0a82d2f20d82256145b0a2e771828d7d5b9b3b325050000000000160014d0c4a3ef09e997b6e99e397e518fe3e41a118ca10140849007326d673eaf5ae263312ce79dfcbfef72a1be92be500ce4387bc48e9de224e31d1cb5790160c3f36dbaed74b970741c49d2c142f1c4a5244530a18ec34d10cb0100";
        private const string DerivationPath = "84'/1'/0'/0/0";
        private static readonly Network Network = Network.TestNet4;
        private static readonly ExtKey MasterKey = new Mnemonic("abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about", Wordlist.English).DeriveExtKey();
        private static readonly string Fingerprint = MasterKey.Neuter().PubKey.GetHDFingerPrint().ToString();
        private static readonly string Tpub = MasterKey.Derive(new KeyPath("84'/1'/0'")).Neuter().ToString(Network);
        private static readonly string ChangeAddress = MasterKey.Derive(new KeyPath("84'/1'/0'/1/0")).Neuter().PubKey.GetAddress(ScriptPubKeyType.Segwit, Network).ToString();

        private readonly NavigationService _navigationService = new();
        private ViewModelBase? _navigatedTo;

        public PageViewModelTest()
        {
            _navigationService.CurrentViewModelChanged += viewModel => _navigatedTo = viewModel;
        }

        private Page1ViewModel CreatePage1(string fundingTxHex = "", string vout = "") =>
            new(_navigationService, new DialogService(new FakeStorageProvider(null)))
            {
                SelectedNetwork = "Testnet4",
                FundingTxHex = fundingTxHex,
                Vout = vout,
            };

        private Page2ViewModel CreatePage2() =>
            new(_navigationService, new DialogService(new FakeStorageProvider(null)), new FundingTxInfo(Network, FundingTxHex, "1", null, null, null));

        private TxPreviewPageViewModel CreatePreview(IStorageFile? fileChosenInSaveDialog, out PSBT psbt)
        {
            var fundingTxInfo = new FundingTxInfo(Network, FundingTxHex, "1", null, null, null);
            psbt = Helper.BuildTx(fundingTxInfo, new OutputSideTxInfo(ChangeAddress, "2", "Test Message!"));
            return new TxPreviewPageViewModel(_navigationService, new DialogService(new FakeStorageProvider(fileChosenInSaveDialog)), psbt, fundingTxInfo);
        }

        [Fact]
        public void Page1_DefaultsToMainnetAndOffersNoTestnet3()
        {
            var page = new Page1ViewModel(_navigationService, new DialogService(new FakeStorageProvider(null)));

            Assert.Equal("Main", page.SelectedNetwork);
            Assert.Equal(new[] { "Main", "Testnet4", "RegTest" }, page.Networks);
            Assert.All(page.Networks, name => Assert.NotNull(Network.GetNetwork(name)));
        }

        [Fact]
        public void Page1_NewPageCannotContinueAndSaysWhatIsMissing()
        {
            Page1ViewModel page = CreatePage1();

            Assert.False(page.NavigateToPage2Command.CanExecute(null));
            Assert.Equal("Enter the funding transaction and output index to continue.", page.Validation.NextStepHint);
            Assert.Equal(new FundingFormValidation(null, null, null, null, null, null, page.Validation.NextStepHint, false), page.Validation);
        }

        [Fact]
        public void Page1_EmptyOptionalFieldsAreNotFlagged()
        {
            Page1ViewModel page = CreatePage1(FundingTxHex, "1");

            page.Xpub = "";
            page.DerivationPath = "";
            page.Fingerprint = "";

            Assert.Equal(new FundingFormValidation(null, null, null, null, null, null, null, true), page.Validation);
            Assert.True(page.NavigateToPage2Command.CanExecute(null));
        }

        [Fact]
        public void Page1_AcceptsInputWithSurroundingWhitespaceAndNavigates()
        {
            Page1ViewModel page = CreatePage1(FundingTxHex + "\r\n", " 1 ");
            page.Xpub = " " + Tpub + "\n";
            page.DerivationPath = DerivationPath + " ";
            page.Fingerprint = " " + Fingerprint;

            page.NavigateToPage2Command.Execute(null);

            Assert.True(page.Validation.CanContinue);
            Assert.IsType<Page2ViewModel>(_navigatedTo);
        }

        [Fact]
        public void Page1_FlagsInvalidFundingTransaction()
        {
            Page1ViewModel page = CreatePage1("02000000zz", "0");

            Assert.NotNull(page.Validation.FundingTxHexError);
            Assert.Equal("Fix the fields marked above to continue.", page.Validation.NextStepHint);
            Assert.False(page.NavigateToPage2Command.CanExecute(null));
        }

        [Theory]
        [InlineData("2", "The funding transaction has 2 outputs, numbered 0 to 1.")]
        [InlineData("abc", "Enter the output index as a whole number: 0, 1, 2…")]
        [InlineData("-1", "Enter the output index as a whole number: 0, 1, 2…")]
        public void Page1_FlagsOutputIndexThatIsNotInTheFundingTransaction(string vout, string expectedError)
        {
            Page1ViewModel page = CreatePage1(FundingTxHex, vout);

            Assert.Equal(expectedError, page.Validation.VoutError);
            Assert.False(page.NavigateToPage2Command.CanExecute(null));
        }

        [Fact]
        public void Page1_FlagsXpubForAnotherNetwork()
        {
            Page1ViewModel page = CreatePage1(FundingTxHex, "1");
            page.Xpub = Tpub;
            page.DerivationPath = DerivationPath;
            page.Fingerprint = Fingerprint;

            page.SelectedNetwork = "Main";

            Assert.Equal("This is not a valid xpub for Main.", page.Validation.XpubError);
            Assert.False(page.NavigateToPage2Command.CanExecute(null));
        }

        [Fact]
        public void Page1_FlagsPartialKeyOrigin()
        {
            Page1ViewModel page = CreatePage1(FundingTxHex, "1");

            page.Xpub = Tpub;

            Assert.NotNull(page.Validation.KeyOriginError);
            Assert.Null(page.Validation.XpubError);
            Assert.False(page.NavigateToPage2Command.CanExecute(null));
        }

        [Fact]
        public void Page1_FlagsMalformedKeyOriginFields()
        {
            Page1ViewModel page = CreatePage1(FundingTxHex, "1");

            page.Xpub = "not an xpub";
            page.DerivationPath = "84'/x";
            page.Fingerprint = "123";

            Assert.NotNull(page.Validation.XpubError);
            Assert.NotNull(page.Validation.DerivationPathError);
            Assert.NotNull(page.Validation.FingerprintError);
            Assert.Null(page.Validation.KeyOriginError);
        }

        private Page1ViewModel CreatePage1WithKeyOrigin(string fundingTxHex, string vout, string derivationPath)
        {
            Page1ViewModel page = CreatePage1(fundingTxHex, vout);
            page.Xpub = Tpub;
            page.DerivationPath = derivationPath;
            page.Fingerprint = Fingerprint;
            return page;
        }

        private static string FundingTxPayingSpendingKey(ScriptPubKeyType scriptType)
        {
            Transaction fundingTx = Network.CreateTransaction();
            fundingTx.Inputs.Add(new TxIn(new OutPoint(uint256.One, 0)));
            fundingTx.Outputs.Add(Money.Satoshis(100_000), MasterKey.Derive(new KeyPath(DerivationPath)).Neuter().PubKey.GetScriptPubKey(scriptType));
            return fundingTx.ToHex();
        }

        [Fact]
        public void Page1_CanContinueWhenTheKeyOriginLeadsToTheFundingKey()
        {
            Page1ViewModel page = CreatePage1WithKeyOrigin(FundingTxHex, "1", DerivationPath);

            Assert.Equal(new FundingFormValidation(null, null, null, null, null, null, null, true), page.Validation);
        }

        [Theory]
        [InlineData("84'/1'/0'/0/5", "The key derived from the xpub and derivation path does not control this output. Check the xpub, the derivation path and the output index.")]
        [InlineData("84'/1'/0'/0'/0", "The derivation path has hardened steps below the xpub, which cannot be derived from a public key.")]
        public void Page1_FlagsKeyOriginThatDoesNotLeadToTheFundingKey(string derivationPath, string expectedError)
        {
            Page1ViewModel page = CreatePage1WithKeyOrigin(FundingTxHex, "1", derivationPath);

            Assert.Equal(expectedError, page.Validation.KeyOriginError);
            Assert.Null(page.Validation.DerivationPathError);
            Assert.False(page.NavigateToPage2Command.CanExecute(null));
        }

        [Fact]
        public void Page1_FlagsKeyOriginThatDoesNotMatchTheSelectedOutput()
        {
            Page1ViewModel page = CreatePage1WithKeyOrigin(FundingTxHex, "0", DerivationPath);

            Assert.NotNull(page.Validation.KeyOriginError);
            Assert.Null(page.Validation.VoutError);
        }

        [Fact]
        public void Page1_FlagsUnsupportedFundingScriptUnderTheOutputIndex()
        {
            Page1ViewModel page = CreatePage1(FundingTxPayingSpendingKey(ScriptPubKeyType.SegwitP2SH), "0");

            Assert.Equal("This output's script type is not supported. Only P2WPKH, P2PKH and P2TR outputs can be spent.", page.Validation.VoutError);
            Assert.False(page.NavigateToPage2Command.CanExecute(null));
        }

        [Fact]
        public void Page1_CanContinueWithKeyOriginForTaprootOutput()
        {
            Page1ViewModel page = CreatePage1WithKeyOrigin(FundingTxPayingSpendingKey(ScriptPubKeyType.TaprootBIP86), "0", DerivationPath);

            Assert.Equal(new FundingFormValidation(null, null, null, null, null, null, null, true), page.Validation);
        }

        [Fact]
        public void Page1_TaprootOutputWithoutKeyOriginCanContinue()
        {
            Page1ViewModel page = CreatePage1(FundingTxPayingSpendingKey(ScriptPubKeyType.TaprootBIP86), "0");

            Assert.True(page.Validation.CanContinue);
        }

        [Fact]
        public void Page2_FlagsChangeAddressForAnotherNetwork()
        {
            Page2ViewModel page = CreatePage2();

            page.ChangeAddress = new Key().PubKey.GetAddress(ScriptPubKeyType.Segwit, Network.Main).ToString();

            Assert.Equal("This is not a valid TestNet4 address.", page.Validation.ChangeAddressError);
        }

        [Theory]
        [InlineData("abc", true, false)]
        [InlineData("0", true, false)]
        [InlineData("10", false, false)]
        [InlineData("10,5", false, true)]
        public void Page2_FlagsInvalidFeeRateAndWarnsAboutHighFeeRate(string feeRate, bool expectError, bool expectWarning)
        {
            Page2ViewModel page = CreatePage2();

            page.FeeRate = feeRate;

            Assert.Equal(expectError, page.Validation.FeeRateError is not null);
            Assert.Equal(expectWarning, page.Validation.FeeRateWarning is not null);
        }

        [Fact]
        public void Page2_CountsMessageBytesAndFlagsTooLongMessage()
        {
            Page2ViewModel page = CreatePage2();

            page.CustomMessage = new string('é', 40) + "x";

            Assert.Equal("81/80 bytes", page.Validation.MessageByteCount);
            Assert.NotNull(page.Validation.MessageError);
        }

        [Fact]
        public void Page2_ShowsBuildErrorInsteadOfCrashingAndClearsItWhenInputChanges()
        {
            Page2ViewModel page = CreatePage2();
            page.ChangeAddress = ChangeAddress;
            page.FeeRate = "10000";

            page.NavigateToTxPreviewCommand.Execute(null);

            Assert.NotNull(page.BuildError);
            Assert.Null(_navigatedTo);

            page.FeeRate = "2";

            Assert.Null(page.BuildError);
        }

        [Fact]
        public void Page2_NavigatesToPreviewWhenTheTransactionCanBeBuilt()
        {
            Page2ViewModel page = CreatePage2();
            page.ChangeAddress = " " + ChangeAddress + " ";
            page.FeeRate = "2";

            page.NavigateToTxPreviewCommand.Execute(null);

            Assert.Null(page.BuildError);
            Assert.IsType<TxPreviewPageViewModel>(_navigatedTo);
        }

        [Fact]
        public void Main_CurrentStepFollowsNavigation()
        {
            var main = new MainViewModel(new DialogService(new FakeStorageProvider(null)));
            var page1 = (Page1ViewModel)main.CurrentViewModel;
            page1.SelectedNetwork = "Testnet4";
            page1.FundingTxHex = FundingTxHex;
            page1.Vout = "1";
            Assert.Equal(1, main.CurrentStep);

            page1.NavigateToPage2Command.Execute(null);
            Assert.Equal(2, main.CurrentStep);

            var page2 = (Page2ViewModel)main.CurrentViewModel;
            page2.ChangeAddress = ChangeAddress;
            page2.FeeRate = "2";
            page2.NavigateToTxPreviewCommand.Execute(null);
            Assert.Equal(3, main.CurrentStep);

            ((TxPreviewPageViewModel)main.CurrentViewModel).NavigateBackCommand.Execute(null);
            Assert.Equal(2, main.CurrentStep);
        }

        [Fact]
        public void Preview_ShowsAmountsThatAddUpToTheFundingOutput()
        {
            TxPreviewPageViewModel preview = CreatePreview(fileChosenInSaveDialog: null, out PSBT psbt);
            Transaction transaction = psbt.GetGlobalTransaction();
            TxOut changeOutput = Assert.Single(transaction.Outputs, output => output.Value > Money.Zero);

            // Output 1 of the funding transaction holds 337,331 sats.
            Assert.Equal(Money.Satoshis(337_331), preview.SpentAmount);
            Assert.Equal(changeOutput.Value, preview.ChangeAmount);
            Assert.Equal(preview.SpentAmount, preview.ChangeAmount + Money.Satoshis(preview.Fee));
            Assert.Equal(psbt.GetFee(), Money.Satoshis(preview.Fee));
        }

        [Fact]
        public async Task Preview_CancellingTheSaveDialogDoesNothing()
        {
            TxPreviewPageViewModel preview = CreatePreview(fileChosenInSaveDialog: null, out _);

            await preview.SavePSBT.Execute();

            Assert.Null(preview.SavedMessage);
            Assert.Null(preview.SaveError);
        }

        [Fact]
        public async Task Preview_SavesTheUnsignedPsbtAndConfirmsTheFileName()
        {
            string directory = Directory.CreateTempSubdirectory().FullName;
            try
            {
                string filePath = Path.Combine(directory, "message.psbt");
                TxPreviewPageViewModel preview = CreatePreview(new FakeStorageFile(filePath), out PSBT psbt);

                await preview.SavePSBT.Execute();

                Assert.Equal("Saved the unsigned PSBT as message.psbt. Sign it with your wallet.", preview.SavedMessage);
                Assert.Null(preview.SaveError);
                Assert.Equal(psbt.ToBase64(), PSBT.Load(File.ReadAllBytes(filePath), Network).ToBase64());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public async Task Preview_ShowsSaveErrorWhenTheFileCannotBeWritten()
        {
            string missingDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            TxPreviewPageViewModel preview = CreatePreview(new FakeStorageFile(Path.Combine(missingDirectory, "message.psbt")), out _);

            await preview.SavePSBT.Execute();

            Assert.Null(preview.SavedMessage);
            Assert.NotNull(preview.SaveError);
        }

        private static async Task InTemporaryDirectory(Func<string, Task> test)
        {
            string directory = Directory.CreateTempSubdirectory().FullName;
            try
            {
                await test(directory);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [Fact]
        public Task Preview_DoesNotSilentlyOverwriteAFileWhenAddingTheExtension() => InTemporaryDirectory(async directory =>
        {
            string existingFile = Path.Combine(directory, "message.psbt");
            File.WriteAllText(existingFile, "existing content");
            TxPreviewPageViewModel preview = CreatePreview(new FakeStorageFile(Path.Combine(directory, "message")), out _);

            await preview.SavePSBT.Execute();

            Assert.Null(preview.SavedMessage);
            Assert.StartsWith("A file named message.psbt already exists and was not replaced.", preview.SaveError);
            Assert.Equal("existing content", File.ReadAllText(existingFile));
            Assert.Equal([existingFile], Directory.GetFileSystemEntries(directory));
        });

        [Fact]
        public Task Preview_ReplacesAConfirmedExistingFileCompletelyWithoutLeavingTemporaryFiles() => InTemporaryDirectory(async directory =>
        {
            string existingFile = Path.Combine(directory, "message.psbt");
            File.WriteAllText(existingFile, new string('x', 10_000));
            TxPreviewPageViewModel preview = CreatePreview(new FakeStorageFile(existingFile), out PSBT psbt);

            await preview.SavePSBT.Execute();

            Assert.Null(preview.SaveError);
            Assert.Equal(psbt.ToBytes(), File.ReadAllBytes(existingFile));
            Assert.Equal([existingFile], Directory.GetFileSystemEntries(directory));
        });

        [Fact]
        public Task Preview_RemovesTheTemporaryFileWhenSavingFails() => InTemporaryDirectory(async directory =>
        {
            string targetThatIsAFolder = Directory.CreateDirectory(Path.Combine(directory, "message.psbt")).FullName;
            TxPreviewPageViewModel preview = CreatePreview(new FakeStorageFile(targetThatIsAFolder), out _);

            await preview.SavePSBT.Execute();

            Assert.NotNull(preview.SaveError);
            Assert.Equal([targetThatIsAFolder], Directory.GetFileSystemEntries(directory));
        });

        [Fact]
        public async Task Preview_RefusesLocationsThatAreNotLocalFiles()
        {
            TxPreviewPageViewModel preview = CreatePreview(new FakeStorageFile("content://documents/message.psbt"), out _);

            await preview.SavePSBT.Execute();

            Assert.Equal("WriteUp can only save to a folder on this computer. Choose another location.", preview.SaveError);
        }

        private sealed class FakeStorageProvider(IStorageFile? fileChosenInSaveDialog) : IStorageProvider
        {
            public bool CanOpen => false;
            public bool CanSave => true;
            public bool CanPickFolder => false;

            public Task<IStorageFile?> SaveFilePickerAsync(FilePickerSaveOptions options) => Task.FromResult(fileChosenInSaveDialog);
            public Task<IStorageFolder?> TryGetFolderFromPathAsync(Uri folderPath) => Task.FromResult<IStorageFolder?>(null);

            public Task<IReadOnlyList<IStorageFile>> OpenFilePickerAsync(FilePickerOpenOptions options) => throw new NotSupportedException();
            public Task<IReadOnlyList<IStorageFolder>> OpenFolderPickerAsync(FolderPickerOpenOptions options) => throw new NotSupportedException();
            public Task<IStorageBookmarkFile?> OpenFileBookmarkAsync(string bookmark) => throw new NotSupportedException();
            public Task<IStorageBookmarkFolder?> OpenFolderBookmarkAsync(string bookmark) => throw new NotSupportedException();
            public Task<IStorageFile?> TryGetFileFromPathAsync(Uri filePath) => throw new NotSupportedException();
            public Task<IStorageFolder?> TryGetWellKnownFolderAsync(WellKnownFolder wellKnownFolder) => throw new NotSupportedException();
        }

        private sealed class FakeStorageFile(string localPath) : IStorageFile
        {
            public string Name => System.IO.Path.GetFileName(localPath);
            public Uri Path => new(localPath);
            public bool CanBookmark => false;

            public Task<Stream> OpenReadAsync() => throw new NotSupportedException();
            public Task<Stream> OpenWriteAsync() => throw new NotSupportedException();
            public Task<StorageItemProperties> GetBasicPropertiesAsync() => throw new NotSupportedException();
            public Task<string?> SaveBookmarkAsync() => throw new NotSupportedException();
            public Task<IStorageFolder?> GetParentAsync() => throw new NotSupportedException();
            public Task DeleteAsync() => throw new NotSupportedException();
            public Task<IStorageItem?> MoveAsync(IStorageFolder destination) => throw new NotSupportedException();
            public void Dispose() { }
        }
    }
}
