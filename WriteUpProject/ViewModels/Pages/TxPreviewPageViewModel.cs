using NBitcoin;
using ReactiveUI;
using System;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Threading.Tasks;
using System.Windows.Input;
using WriteUpProject.Models;
using WriteUpProject.Navigation;
using WriteUpProject.Services;

namespace WriteUpProject.ViewModels.Pages
{
    public class TxPreviewPageViewModel : ViewModelBase
    {
        private NavigationService _navigationService;
        private DialogService _dialogService;
        private PSBT _psbt;
        private Transaction _transaction;
        private Network _network;
        private BitcoinAddress _changeAddress;
        private string _message;
        private int _fee;
        private Money _spentAmount;
        private Money _changeAmount;
        private string? _savedMessage;
        private string? _saveError;

        // To calculate fee
        private FundingTxInfo _fundingTxInfo;

        public TxPreviewPageViewModel(NavigationService navigationService, DialogService dialogService, PSBT psbt, FundingTxInfo fundingTxInfo)
        {
            _navigationService = navigationService;
            _dialogService = dialogService;
            _psbt = psbt;
            _transaction = psbt.GetGlobalTransaction();
            _network = fundingTxInfo.Network;
            _fundingTxInfo = fundingTxInfo;
            _changeAddress = GetChangeAddress(_transaction);
            _message = GetMessageFromTx(_transaction);
            _fee = GetFeePaid();
            _spentAmount = Crypto.Helper.GetFundingOutputValue(fundingTxInfo);
            _changeAmount = Crypto.Helper.GetChangeOutput(_transaction)?.Value ?? throw new Exception("Couldn't find the change output in the transaction.");
            SavePSBT = ReactiveCommand.CreateFromTask(SavePSBTtoDrive);
            NavigateBackCommand = ReactiveCommand.Create(_navigationService.NavigateBack);
        }

        public PSBT Psbt 
        {
            get => _psbt;
        }

        public Transaction Transaction 
        {
            get => _transaction;
        }
        public Network Network => _network;
        public int InputCount => Transaction.Inputs.Count;
        public int OutputCount => Transaction.Outputs.Count;
        public BitcoinAddress ChangeAddress 
        {
            get => _changeAddress;
        }
        public string Message { get => _message; }
        public int Fee { get => _fee; }
        public Money SpentAmount => _spentAmount;
        public Money ChangeAmount => _changeAmount;

        public ICommand NavigateBackCommand { get; }

        public ReactiveCommand<Unit, Unit> SavePSBT { get; }

        public string? SavedMessage
        {
            get => _savedMessage;
            private set => SetProperty(ref _savedMessage, value);
        }

        public string? SaveError
        {
            get => _saveError;
            private set => SetProperty(ref _saveError, value);
        }

        private async Task SavePSBTtoDrive()
        {
            PsbtExportResult result;

            try
            {
                result = await _dialogService.ExportTransactionAsBinary(Psbt);
            }
            catch (UnauthorizedAccessException)
            {
                ShowSaveResult(savedMessage: null, saveError: "WriteUp is not allowed to save to that location. Choose another folder.");
                return;
            }
            catch (IOException)
            {
                ShowSaveResult(savedMessage: null, saveError: "The file could not be saved. Check the location and try again.");
                return;
            }

            switch (result.Status)
            {
                case PsbtExportStatus.Saved:
                    ShowSaveResult(savedMessage: $"Saved the unsigned PSBT as {result.FileName}. Sign it with your wallet.", saveError: null);
                    break;
                case PsbtExportStatus.WouldOverwriteExistingFile:
                    ShowSaveResult(savedMessage: null, saveError: $"A file named {result.FileName} already exists and was not replaced. Save again with another name, or type the full name including .psbt to replace it.");
                    break;
                case PsbtExportStatus.NotALocalFile:
                    ShowSaveResult(savedMessage: null, saveError: "WriteUp can only save to a folder on this computer. Choose another location.");
                    break;
            }
        }

        private void ShowSaveResult(string? savedMessage, string? saveError)
        {
            SavedMessage = savedMessage;
            SaveError = saveError;
        }
        private string GetMessageFromTx(Transaction transaction)
        {
            return Crypto.Helper.ExtractMessageFromOutput(transaction.Outputs.FirstOrDefault(output => output.Value == Money.Zero) ?? throw new Exception("Couldn't find OP RETURN message output with zero value."));
        }
        private int GetFeePaid()
        {
            return Crypto.Helper.ExtractFee(Transaction, _fundingTxInfo);
        }

        private BitcoinAddress GetChangeAddress(Transaction transaction)
        {
            Script script = Crypto.Helper.GetChangeAddress(transaction) ?? throw new System.Exception("Couldn't get change address from Transaction.");
            return script.GetDestinationAddress(_network) ?? throw new System.Exception("Couldn't convert script to Destination address");
        }
    }
}
