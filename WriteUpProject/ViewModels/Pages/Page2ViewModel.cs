using NBitcoin;
using ReactiveUI;
using System;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Input;
using WriteUpProject.Crypto;
using WriteUpProject.Models;
using WriteUpProject.Navigation;
using WriteUpProject.Services;

namespace WriteUpProject.ViewModels.Pages
{
    public class Page2ViewModel : ViewModelBase
    {
        private const decimal HighFeeRateWarningThreshold = 10;

        private readonly NavigationService _navigationService;
        private FundingTxInfo _fundingTxInfo;
        private readonly DialogService _dialogService;
        private readonly ObservableAsPropertyHelper<OutputFormValidation> _validation;
        private string _changeAddress = string.Empty;
        private string _feeRate = string.Empty;
        private string _customMessage = string.Empty;
        private string? _buildError;

        public Network Network => _fundingTxInfo.Network;

        public string ChangeAddress
        {
            get => _changeAddress;
            set => SetProperty(ref _changeAddress, value);
        }

        public string FeeRate
        {
            get => _feeRate;
            set => SetProperty(ref _feeRate, value);
        }

        public string CustomMessage
        {
            get => _customMessage;
            set => SetProperty(ref _customMessage, value);
        }

        public OutputFormValidation Validation => _validation.Value;

        public string? BuildError
        {
            get => _buildError;
            private set => SetProperty(ref _buildError, value);
        }

        public ICommand NavigateToTxPreviewCommand { get; }
        public ICommand NavigateBackCommand { get; }

        public Page2ViewModel(NavigationService navigationService, DialogService dialogService, FundingTxInfo dataFromPage1)
        {
            _navigationService = navigationService;
            _fundingTxInfo = dataFromPage1;
            _dialogService = dialogService;

            IObservable<(string, string, string)> inputs = this.WhenAnyValue(x => x.ChangeAddress, x => x.FeeRate, x => x.CustomMessage);

            _validation = inputs
                .Select(_ => Validate())
                .ToProperty(this, x => x.Validation, initialValue: Validate());

            inputs.Subscribe(_ => BuildError = null);

            NavigateToTxPreviewCommand = ReactiveCommand.Create(NavigateToTxPreview, this.WhenAnyValue(x => x.Validation).Select(validation => validation.CanContinue));
            NavigateBackCommand = ReactiveCommand.Create(_navigationService.NavigateBack);
        }

        private void NavigateToTxPreview()
        {
            OutputSideTxInfo outputSideTxInfo = new(ChangeAddress.Trim(), FeeRate, CustomMessage);
            PSBT psbt;

            try
            {
                psbt = Helper.BuildTx(_fundingTxInfo, outputSideTxInfo);
            }
            catch (Exception exception) when (exception is NotEnoughFundsException or NotSupportedException or ArgumentException)
            {
                BuildError = exception.Message;
                return;
            }

            _navigationService.NavigateTo(new TxPreviewPageViewModel(_navigationService, _dialogService, psbt, _fundingTxInfo));
        }

        private OutputFormValidation Validate()
        {
            string changeAddress = ChangeAddress.Trim();
            Network network = _fundingTxInfo.Network;

            string? changeAddressError = changeAddress.Length > 0 && !ValidatorService.ValidateChangeAddress(changeAddress, network)
                ? $"This is not a valid {network.Name} address."
                : null;

            bool isFeeRateValid = Helper.TryParseFeeRate(FeeRate, out NBitcoin.FeeRate? feeRate);

            string? feeRateError = !string.IsNullOrWhiteSpace(FeeRate) && !isFeeRateValid
                ? "Enter a fee rate above 0 in sat/vB, e.g. 2 or 2.5 (at most 3 decimal places)."
                : null;

            string? feeRateWarning = feeRate?.SatoshiPerByte > HighFeeRateWarningThreshold
                ? "This is a high fee rate. Check current network fees before continuing."
                : null;

            (bool isMessageValid, int messageByteLength) = ValidatorService.ValidateMessage(CustomMessage);
            string? messageError = isMessageValid ? null : "The message is too long. Shorten it to 80 bytes or less.";

            bool hasError = new[] { changeAddressError, feeRateError, messageError }.Any(error => error is not null);
            bool isMissingRequiredInput = changeAddress.Length == 0 || string.IsNullOrWhiteSpace(FeeRate);
            bool canContinue = !hasError && !isMissingRequiredInput;

            string? nextStepHint = canContinue ? null
                : isMissingRequiredInput && !hasError ? "Enter the change address and fee rate to continue."
                : "Fix the fields marked above to continue.";

            return new OutputFormValidation(changeAddressError, feeRateError, feeRateWarning, $"{messageByteLength}/80 bytes", messageError, nextStepHint, canContinue);
        }
    }
}
