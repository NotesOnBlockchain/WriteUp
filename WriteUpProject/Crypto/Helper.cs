using NBitcoin;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using WriteUpProject.Models;

namespace WriteUpProject.Crypto
{
    public static class Helper
    {
        public static bool TryParseOutputIndex(string? text, out uint outputIndex)
        {
            return uint.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out outputIndex);
        }

        public static bool ValidateMessageBytesLength(byte[] messageBytes)
        {
            int maximumAllowedBytesForMessage = 80;

            if (messageBytes.Length > maximumAllowedBytesForMessage) 
            {
                return false;
            }

            return true;
        }

        public static BitcoinAddress GetAddressFromString(string address, Network network) 
        {
            return BitcoinAddress.Create(address, network);
        }

        public static PSBT BuildTx(FundingTxInfo fundingTxInfo, OutputSideTxInfo outputSideTxInfo)
        {
            if (!TryParseFundingInput(fundingTxInfo, out FundingInput? fundingInput, out FundingInputProblem? problem))
            {
                throw problem.IsUnsupported ? new NotSupportedException(problem.Message) : new ArgumentException(problem.Message);
            }

            Network network = fundingTxInfo.Network;
            byte[] messageBytes = Encoding.UTF8.GetBytes(outputSideTxInfo.Message);
            BitcoinAddress changeAddress = GetAddressFromString(outputSideTxInfo.ChangeAddress, network);
            FeeRate feeRate = TryParseFeeRate(outputSideTxInfo.FeeRate, out FeeRate? parsedFeeRate)
                ? parsedFeeRate
                : throw new ArgumentException("The fee rate must be a positive number of sat/vB with at most 3 decimal places.");

            Script opReturnScript = TxNullDataTemplate.Instance.GenerateScriptPubKey(messageBytes);
            TxOut opReturnOutput = new(Money.Zero, opReturnScript);

            Coin fundingCoin = new Coin(fundingInput.FundingTx, fundingInput.Vout);

            TxIn txIn = new TxIn(fundingCoin.Outpoint);

            Money change = CalcChangeForSelfSpend(network, fundingCoin, changeAddress.ScriptPubKey, opReturnScript, feeRate);
            TxOut changeOutput = new TxOut(change, changeAddress);

            var tx = network.CreateTransaction();
            tx.Inputs.Add(txIn);
            tx.Outputs.Add(changeOutput);
            tx.Outputs.Add(opReturnOutput);

            PSBT psbt = PSBT.FromTransaction(tx, network);
            AddFundingUtxo(psbt.Inputs[0], fundingCoin, fundingInput.FundingTx);

            if (fundingInput.KeyOrigin is not null)
            {
                AddKeyOrigin(psbt.Inputs[0], fundingCoin.ScriptPubKey, fundingInput.KeyOrigin);
            }

            return psbt;
        }

        // BIP371: Taproot signers look for the x-only internal key in PSBT_IN_TAP_BIP32_DERIVATION, not PSBT_IN_BIP32_DERIVATION.
        private static void AddKeyOrigin(PSBTInput input, Script fundingScript, SpendingKeyOrigin keyOrigin)
        {
            if (PayToTaprootTemplate.Instance.CheckScriptPubKey(fundingScript))
            {
                TaprootInternalPubKey internalKey = keyOrigin.SpendingPubKey.TaprootInternalKey;
                input.TaprootInternalKey = internalKey;
                input.HDTaprootKeyPaths.Add(internalKey.AsTaprootPubKey(), new TaprootKeyPath(keyOrigin.RootedKeyPath));
                return;
            }

            input.AddKeyPath(keyOrigin.SpendingPubKey, keyOrigin.RootedKeyPath);
        }

        public static FundingInputProblem? CheckFundingInput(FundingTxInfo fundingTxInfo)
        {
            return TryParseFundingInput(fundingTxInfo, out _, out FundingInputProblem? problem) ? null : problem;
        }

        private record SpendingKeyOrigin(PubKey SpendingPubKey, RootedKeyPath RootedKeyPath);

        private record FundingInput(Transaction FundingTx, uint Vout, SpendingKeyOrigin? KeyOrigin);

        private static bool TryParseFundingInput(FundingTxInfo fundingTxInfo, [NotNullWhen(true)] out FundingInput? fundingInput, [NotNullWhen(false)] out FundingInputProblem? problem)
        {
            fundingInput = null;

            if (!Transaction.TryParse(fundingTxInfo.FundingTxHex, fundingTxInfo.Network, out Transaction? fundingTx))
            {
                problem = new FundingInputProblem(FundingInputField.FundingTransaction, "The funding transaction is not a valid raw transaction in hex.");
                return false;
            }

            int outputCount = fundingTx.Outputs.Count;

            if (!TryParseOutputIndex(fundingTxInfo.Vout, out uint vout) || vout >= outputCount)
            {
                string message = outputCount == 1
                    ? "The funding transaction has only one output, at index 0."
                    : $"The funding transaction has {outputCount} outputs, numbered 0 to {outputCount - 1}.";
                problem = new FundingInputProblem(FundingInputField.OutputIndex, message);
                return false;
            }

            Script fundingScript = fundingTx.Outputs[vout].ScriptPubKey;

            if (!IsSupportedFundingScript(fundingScript))
            {
                problem = new FundingInputProblem(FundingInputField.OutputIndex, UnsupportedFundingScriptMessage, IsUnsupported: true);
                return false;
            }

            problem = GetKeyOriginProblem(fundingTxInfo, fundingScript, out SpendingKeyOrigin? keyOrigin);

            if (problem is not null)
            {
                return false;
            }

            fundingInput = new FundingInput(fundingTx, vout, keyOrigin);
            return true;
        }

        private static FundingInputProblem? GetKeyOriginProblem(FundingTxInfo fundingTxInfo, Script fundingScript, out SpendingKeyOrigin? keyOrigin)
        {
            keyOrigin = null;

            if (fundingTxInfo.HasNoKeyOrigin)
            {
                return null;
            }

            if (!fundingTxInfo.HasCompleteKeyOrigin)
            {
                return KeyOriginProblem("Provide all of the xpub, derivation path and master fingerprint, or none of them.");
            }

            if (!TryParseXpub(fundingTxInfo.Xpub, fundingTxInfo.Network, out ExtPubKey? xpub))
            {
                return KeyOriginProblem("The xpub is not valid for the selected network.");
            }

            if (!KeyPath.TryParse(fundingTxInfo.DerivationPath, out KeyPath? derivationPath) || derivationPath is null)
            {
                return KeyOriginProblem("The derivation path is not valid.");
            }

            if (!HDFingerprint.TryParse(fundingTxInfo.Fingerprint, out HDFingerprint fingerprint))
            {
                return KeyOriginProblem("The master fingerprint is not valid.");
            }

            if (!TryDeriveSpendingPubKey(xpub, derivationPath, out PubKey? spendingPubKey, out string? derivationProblem))
            {
                return KeyOriginProblem(derivationProblem);
            }

            if (!IsControlledBy(fundingScript, spendingPubKey))
            {
                string taprootNote = PayToTaprootTemplate.Instance.CheckScriptPubKey(fundingScript)
                    ? " Only Taproot outputs without a script tree (BIP86) are supported."
                    : string.Empty;
                return KeyOriginProblem("The key derived from the xpub and derivation path does not control this output. Check the xpub, the derivation path and the output index." + taprootNote);
            }

            keyOrigin = new SpendingKeyOrigin(spendingPubKey, new RootedKeyPath(fingerprint, derivationPath));
            return null;
        }

        private static FundingInputProblem KeyOriginProblem(string message) => new(FundingInputField.KeyOrigin, message);

        private static bool IsControlledBy(Script fundingScript, PubKey spendingPubKey)
        {
            return fundingScript == spendingPubKey.GetScriptPubKey(ScriptPubKeyType.Segwit)
                || fundingScript == spendingPubKey.GetScriptPubKey(ScriptPubKeyType.Legacy)
                || fundingScript == spendingPubKey.GetScriptPubKey(ScriptPubKeyType.TaprootBIP86);
        }

        private static bool TryDeriveSpendingPubKey(ExtPubKey xpub, KeyPath fullDerivationPath, [NotNullWhen(true)] out PubKey? spendingPubKey, [NotNullWhen(false)] out string? problem)
        {
            spendingPubKey = null;
            int xpubDepth = xpub.Depth;

            if (fullDerivationPath.Length < xpubDepth)
            {
                problem = "The derivation path is shorter than the xpub's depth, so the xpub cannot be on this path.";
                return false;
            }

            if (xpubDepth > 0 && fullDerivationPath.Indexes[xpubDepth - 1] != xpub.Child)
            {
                problem = "The xpub is not on the given derivation path.";
                return false;
            }

            KeyPath pathBelowXpub = new KeyPath(fullDerivationPath.Indexes.Skip(xpubDepth).ToArray());

            if (pathBelowXpub.IsHardenedPath)
            {
                problem = "The derivation path has hardened steps below the xpub, which cannot be derived from a public key.";
                return false;
            }

            spendingPubKey = xpub.Derive(pathBelowXpub).PubKey;
            problem = null;
            return true;
        }

        public static bool TryParseXpub(string xpub, Network network, [NotNullWhen(true)] out ExtPubKey? extPubKey)
        {
            try
            {
                extPubKey = ExtPubKey.Parse(xpub, network);
                return true;
            }
            catch (FormatException)
            {
                extPubKey = null;
                return false;
            }
        }

        private static void AddFundingUtxo(PSBTInput input, Coin fundingCoin, Transaction fundingTx)
        {
            input.NonWitnessUtxo = fundingTx;

            if (PayToWitTemplate.Instance.CheckScriptPubKey(fundingCoin.ScriptPubKey))
            {
                input.WitnessUtxo = fundingCoin.TxOut;
            }
        }

        public static bool TryParseAddress(string address, Network network)
        {
            // Too long URIs/Bitcoin address are unsupported.
            if (address.Length > 1000)
            {
                return false;
            }

            // Parse a Bitcoin address (not BIP21 URI string)
            if (!address.StartsWith("bitcoin:", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    Network.Parse<BitcoinAddress>(address, network);
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            return false;
        }

        // Either '.' or ',' is the decimal separator, whatever the system culture; no thousands separators.
        private static readonly Regex FeeRatePattern = new(@"^[0-9]{1,9}([.,][0-9]{1,3})?$");

        public static bool TryParseFeeRate(string? text, [NotNullWhen(true)] out FeeRate? feeRate)
        {
            feeRate = null;
            string trimmed = text?.Trim() ?? string.Empty;

            if (!FeeRatePattern.IsMatch(trimmed))
            {
                return false;
            }

            decimal satoshiPerVByte = decimal.Parse(trimmed.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

            if (satoshiPerVByte <= 0)
            {
                return false;
            }

            feeRate = new FeeRate(satoshiPerVByte);
            return true;
        }

        public static Money CalcChangeForSelfSpend(Network network, Coin fundingCoin, Script changeScript, Script opReturnScript, FeeRate feeRate)
        {
            if (!IsSupportedFundingScript(fundingCoin.ScriptPubKey))
            {
                throw new NotSupportedException(UnsupportedFundingScriptMessage);
            }

            // Build a skeleton tx
            var tx = network.CreateTransaction();
            tx.Inputs.Add(new TxIn(fundingCoin.Outpoint));

            // Outputs: placeholder change + OP_RETURN
            tx.Outputs.Add(new TxOut(Money.Zero, changeScript)); // will set value after fee calc
            tx.Outputs.Add(new TxOut(Money.Zero, opReturnScript)); // OP_RETURN is always zero

            TransactionBuilder sizeEstimator = network.CreateTransactionBuilder();
            sizeEstimator.AddCoins(fundingCoin);
            int vsize = sizeEstimator.EstimateSize(tx, virtualSize: true);
            Money fee = feeRate.GetFee(vsize);

            Money change = fundingCoin.Amount - fee;
            EnsureChangeIsSpendable(change, changeScript);
            return change;
        }

        private const string UnsupportedFundingScriptMessage = "This output's script type is not supported. Only P2WPKH, P2PKH and P2TR outputs can be spent.";

        private static bool IsSupportedFundingScript(Script fundingScript)
        {
            return PayToWitPubKeyHashTemplate.Instance.CheckScriptPubKey(fundingScript)
                || PayToPubkeyHashTemplate.Instance.CheckScriptPubKey(fundingScript)
                || PayToTaprootTemplate.Instance.CheckScriptPubKey(fundingScript);
        }

        private static void EnsureChangeIsSpendable(Money change, Script changeScript)
        {
            TxOut changeOutput = new TxOut(change, changeScript);
            Money missing = changeOutput.GetDustThreshold() - change;

            if (change <= Money.Zero)
            {
                throw new NotEnoughFundsException("The funding output is too small to pay the fee at this fee rate. Lower the fee rate or use a larger funding output.", null, missing);
            }

            if (changeOutput.IsDust())
            {
                throw new OutputTooSmallException("The change left after the fee is below the dust limit, so the transaction would not be relayed. Lower the fee rate or use a larger funding output.", null, missing, OutputTooSmallException.ErrorType.TooSmallAfterSubtractedFee, changeOutput);
            }
        }

        public static TxOut? GetChangeOutput(Transaction transaction)
        {
            return transaction.Outputs.FirstOrDefault(output => output.Value > Money.Zero);
        }

        public static Script? GetChangeAddress(Transaction transaction)
        {
            return GetChangeOutput(transaction)?.ScriptPubKey;
        }

        public static string ExtractMessageFromOutput(TxOut txOut)
        {
            if (txOut.Value > Money.Zero)
            {
                throw new Exception("OP_RETURN output not supposed to have any value.");
            }

            var script = txOut.ScriptPubKey.ExtractScriptCode(-1);
            var parts = script.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            string hex = parts[1];

            // Convert hex -> byte[]
            byte[] bytes = Enumerable.Range(0, hex.Length / 2)
                .Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16))
                .ToArray();

            // Decode to string
            string message = Encoding.UTF8.GetString(bytes);
            return message;
        }

        public static int ExtractFee(Transaction createdTx, FundingTxInfo fundingTxInfo)
        {
            Money fundingOutputValue = GetFundingOutputValue(fundingTxInfo);

            Money customMessageTxOutput = GetChangeOutput(createdTx)?.Value ?? throw new Exception("Didn't create change output. Aborting.");

            return (int)fundingOutputValue.Satoshi - (int)customMessageTxOutput.Satoshi;
        }

        public static Money GetFundingOutputValue(FundingTxInfo fundingTxInfo)
        {
            Transaction fundingTx = Transaction.Parse(fundingTxInfo.FundingTxHex, fundingTxInfo.Network);
            return fundingTx.Outputs[int.Parse(fundingTxInfo.Vout)].Value;
        }
    }
}
