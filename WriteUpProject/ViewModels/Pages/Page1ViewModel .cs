using NBitcoin;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Input;
using WriteUpProject.Crypto;
using WriteUpProject.Models;
using WriteUpProject.Navigation;
using WriteUpProject.Services;

namespace WriteUpProject.ViewModels.Pages
{
    public class Page1ViewModel : ViewModelBase
    {
        private readonly NavigationService _navigationService;
        private readonly DialogService _dialogService;
        private readonly ObservableAsPropertyHelper<FundingFormValidation> _validation;
        private string _selectedNetwork = "Main";
        private string _fundingTxHex = string.Empty;
        private string _vout = string.Empty;
        private string? _xpub;
        private string? _derivationPath;
        private string? _fingerprint;

        public List<string> Networks { get; } = new()
        {
            "Main",
            "Testnet",
            "Testnet4",
            "RegTest"
        };

        public string SelectedNetwork
        {
            get => _selectedNetwork;
            set => SetProperty(ref _selectedNetwork, value);
        }

        public string FundingTxHex
        {
            get => _fundingTxHex;
            set => SetProperty(ref _fundingTxHex, value);
        }

        public string Vout
        {
            get => _vout;
            set => SetProperty(ref _vout, value);
        }

        public string? Xpub
        {
            get => _xpub;
            set => SetProperty(ref _xpub, value);
        }

        public string? DerivationPath
        {
            get => _derivationPath;
            set => SetProperty(ref _derivationPath, value);
        }

        public string? Fingerprint
        {
            get => _fingerprint;
            set => SetProperty(ref _fingerprint, value);
        }

        public FundingFormValidation Validation => _validation.Value;

        public ICommand NavigateToPage2Command { get; }

        public Page1ViewModel(NavigationService navigationService, DialogService dialogService)
        {
            _navigationService = navigationService;
            _dialogService = dialogService;

            _validation = this
                .WhenAnyValue(x => x.SelectedNetwork, x => x.FundingTxHex, x => x.Vout, x => x.Xpub, x => x.DerivationPath, x => x.Fingerprint)
                .Select(_ => Validate(CreateFundingTxInfo()))
                .ToProperty(this, x => x.Validation, initialValue: Validate(CreateFundingTxInfo()));

            NavigateToPage2Command = ReactiveCommand.Create(NavigateToPage2, this.WhenAnyValue(x => x.Validation).Select(validation => validation.CanContinue));
        }

        private void NavigateToPage2()
        {
            _navigationService.NavigateTo(new Page2ViewModel(_navigationService, _dialogService, CreateFundingTxInfo()));
        }

        private FundingTxInfo CreateFundingTxInfo()
        {
            Network network = Network.GetNetwork(SelectedNetwork) ?? throw new Exception("Invalid Network.");
            return new FundingTxInfo(network, Trimmed(FundingTxHex), Trimmed(Vout), Trimmed(Xpub), Trimmed(DerivationPath), Trimmed(Fingerprint));
        }

        private static string Trimmed(string? text) => text?.Trim() ?? string.Empty;

        private FundingFormValidation Validate(FundingTxInfo fundingTxInfo)
        {
            int? outputCount = fundingTxInfo.FundingTxHex.Length == 0
                ? null
                : ValidatorService.GetFundingTxOutputCount(fundingTxInfo.FundingTxHex, fundingTxInfo.Network);

            string? fundingTxHexError = fundingTxInfo.FundingTxHex.Length > 0 && outputCount is null
                ? "This is not a valid raw transaction in hex."
                : null;

            string? xpubError = !string.IsNullOrEmpty(fundingTxInfo.Xpub) && !ValidatorService.ValidateXpub(fundingTxInfo.Xpub, fundingTxInfo.Network)
                ? $"This is not a valid xpub for {SelectedNetwork}."
                : null;

            string? derivationPathError = !string.IsNullOrEmpty(fundingTxInfo.DerivationPath) && !ValidatorService.ValidateDerivationPath(fundingTxInfo.DerivationPath)
                ? "This is not a valid derivation path, e.g. 84'/1'/0'/0/0."
                : null;

            string? fingerprintError = !string.IsNullOrEmpty(fundingTxInfo.Fingerprint) && !ValidatorService.ValidateFingerprint(fundingTxInfo.Fingerprint)
                ? "The fingerprint must be 8 hexadecimal characters, e.g. 1a2b3c4d."
                : null;

            string? keyOriginError = !fundingTxInfo.HasNoKeyOrigin && !fundingTxInfo.HasCompleteKeyOrigin
                ? "Fill in the xpub, derivation path and fingerprint together, or leave all three empty."
                : null;

            string? voutError = GetVoutError(fundingTxInfo.Vout, outputCount);

            bool hasError = new[] { fundingTxHexError, voutError, xpubError, derivationPathError, fingerprintError, keyOriginError }.Any(error => error is not null);
            bool isMissingRequiredInput = fundingTxInfo.FundingTxHex.Length == 0 || fundingTxInfo.Vout.Length == 0;
            bool canContinue = !hasError && !isMissingRequiredInput && ValidatorService.ValidateKeyOrigin(fundingTxInfo);

            string? nextStepHint = canContinue ? null
                : isMissingRequiredInput && !hasError ? "Enter the funding transaction and output index to continue."
                : "Fix the fields marked above to continue.";

            return new FundingFormValidation(fundingTxHexError, voutError, xpubError, derivationPathError, fingerprintError, keyOriginError, nextStepHint, canContinue);
        }

        private static string? GetVoutError(string vout, int? outputCount)
        {
            if (vout.Length == 0)
            {
                return null;
            }

            if (!Helper.TryParseOutputIndex(vout, out uint outputIndex))
            {
                return "Enter the output index as a whole number: 0, 1, 2…";
            }

            if (outputCount is int count && outputIndex >= count)
            {
                return count == 1
                    ? "The funding transaction has only one output, at index 0."
                    : $"The funding transaction has {count} outputs, numbered 0 to {count - 1}.";
            }

            return null;
        }
    }
}
