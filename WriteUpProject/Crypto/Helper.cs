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
            Network network = fundingTxInfo.Network;
            byte[] messageBytes = Encoding.UTF8.GetBytes(outputSideTxInfo.Message);
            BitcoinAddress changeAddress = GetAddressFromString(outputSideTxInfo.ChangeAddress, network);
            Transaction prevTx = Transaction.Parse(fundingTxInfo.FundingTxHex, network);
            uint vout = TryParseOutputIndex(fundingTxInfo.Vout, out uint parsedVout) && parsedVout < prevTx.Outputs.Count
                ? parsedVout
                : throw new ArgumentException("The output index does not exist in the funding transaction.");
            FeeRate feeRate = TryParseFeeRate(outputSideTxInfo.FeeRate, out FeeRate? parsedFeeRate)
                ? parsedFeeRate
                : throw new ArgumentException("The fee rate must be a positive number of sat/vB with at most 3 decimal places.");

            // Legacy wallet
            if (fundingTxInfo.HasNoKeyOrigin)
            {
                return BuildTx(network, messageBytes, prevTx, vout, changeAddress, feeRate);
            }

            if (!fundingTxInfo.HasCompleteKeyOrigin)
            {
                throw new ArgumentException("Provide all of the xpub, derivation path and master fingerprint, or none of them.");
            }

            ExtPubKey xpub = ExtPubKey.Parse(fundingTxInfo.Xpub, network);
            KeyPath derivationPath = KeyPath.Parse(fundingTxInfo.DerivationPath);
            HDFingerprint fp = HDFingerprint.Parse(fundingTxInfo.Fingerprint);


            return BuildTx(network, messageBytes, prevTx, vout, xpub, derivationPath, fp,changeAddress, feeRate);
        }

        public static PSBT BuildTx(Network network, byte[] messageBytes, Transaction prevTx, uint vout, ExtPubKey xpub, KeyPath derivationPath, HDFingerprint fp, BitcoinAddress changeAddress, FeeRate fee)
        {
            PubKey spendingPubKey = DeriveSpendingPubKey(xpub, derivationPath);
            EnsurePubKeyControlsFundingOutput(spendingPubKey, prevTx.Outputs[vout]);

            Script opReturnScript = TxNullDataTemplate.Instance.GenerateScriptPubKey(messageBytes);
            TxOut opReturnOutput = new(Money.Zero, opReturnScript);

            Coin fundingCoin = new Coin(prevTx, vout);

            TxIn txIn = new TxIn(fundingCoin.Outpoint);

            Money change = CalcChangeForSelfSpend(network, fundingCoin, changeAddress.ScriptPubKey, opReturnScript, fee);
            TxOut changeOutput = new TxOut(change, changeAddress);

            var tx = network.CreateTransaction();
            tx.Inputs.Add(txIn);
            tx.Outputs.Add(changeOutput);
            tx.Outputs.Add(opReturnOutput);

            PSBT psbt = PSBT.FromTransaction(tx, network);

            AddFundingUtxo(psbt.Inputs[0], fundingCoin, prevTx);
            psbt.Inputs[0].AddKeyPath(spendingPubKey, new RootedKeyPath(fp, derivationPath));

            return psbt;
        }

        public static PubKey DeriveSpendingPubKey(ExtPubKey xpub, KeyPath fullDerivationPath)
        {
            int xpubDepth = xpub.Depth;

            if (fullDerivationPath.Length < xpubDepth)
            {
                throw new ArgumentException("The derivation path is shorter than the xpub's depth, so the xpub cannot be on this path.");
            }

            if (xpubDepth > 0 && fullDerivationPath.Indexes[xpubDepth - 1] != xpub.Child)
            {
                throw new ArgumentException("The xpub is not on the given derivation path.");
            }

            KeyPath pathBelowXpub = new KeyPath(fullDerivationPath.Indexes.Skip(xpubDepth).ToArray());

            if (pathBelowXpub.IsHardenedPath)
            {
                throw new ArgumentException("The derivation path has hardened steps below the xpub, which cannot be derived from a public key.");
            }

            return xpub.Derive(pathBelowXpub).PubKey;
        }

        private static void EnsurePubKeyControlsFundingOutput(PubKey pubKey, TxOut fundingOutput)
        {
            Script fundingScript = fundingOutput.ScriptPubKey;

            bool isSupportedScriptType = PayToWitPubKeyHashTemplate.Instance.CheckScriptPubKey(fundingScript)
                || PayToPubkeyHashTemplate.Instance.CheckScriptPubKey(fundingScript);

            if (!isSupportedScriptType)
            {
                throw new NotSupportedException("The funding output's script type is not supported. Only P2WPKH and P2PKH outputs can be spent with key-origin information.");
            }

            if (fundingScript != pubKey.GetScriptPubKey(ScriptPubKeyType.Segwit)
                && fundingScript != pubKey.GetScriptPubKey(ScriptPubKeyType.Legacy))
            {
                throw new ArgumentException("The key derived from the xpub and derivation path does not control the funding output. Check the xpub, the derivation path and the output index.");
            }
        }

        // Legacy wallet support
        public static PSBT BuildTx(Network network, byte[] messageBytes, Transaction prevTx, uint vout, BitcoinAddress changeAddress, FeeRate fee)
        {
            Script opReturnScript = TxNullDataTemplate.Instance.GenerateScriptPubKey(messageBytes);
            TxOut opReturnOutput = new(Money.Zero, opReturnScript);

            Coin fundingCoin = new Coin(prevTx, vout);

            TxIn txIn = new TxIn(fundingCoin.Outpoint);

            Money change = CalcChangeForSelfSpend(network, fundingCoin, changeAddress.ScriptPubKey, opReturnScript, fee);
            TxOut changeOutput = new TxOut(change, changeAddress);

            var tx = network.CreateTransaction();
            tx.Inputs.Add(txIn);
            tx.Outputs.Add(changeOutput);
            tx.Outputs.Add(opReturnOutput);

            PSBT psbt = PSBT.FromTransaction(tx, network);
            AddFundingUtxo(psbt.Inputs[0], fundingCoin, prevTx);
            return psbt;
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
            EnsureSpendingSizeCanBeEstimated(fundingCoin.ScriptPubKey);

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

        private static void EnsureSpendingSizeCanBeEstimated(Script fundingScript)
        {
            bool isSupportedScriptType = PayToWitPubKeyHashTemplate.Instance.CheckScriptPubKey(fundingScript)
                || PayToPubkeyHashTemplate.Instance.CheckScriptPubKey(fundingScript)
                || PayToTaprootTemplate.Instance.CheckScriptPubKey(fundingScript);

            if (!isSupportedScriptType)
            {
                throw new NotSupportedException("The funding output's script type is not supported. Only P2WPKH, P2PKH and P2TR outputs can be spent.");
            }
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

        public static Script? GetChangeAddress(Transaction transaction)
        {
            return transaction.Outputs.FirstOrDefault(output => output.Value > Money.Zero)?.ScriptPubKey;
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
            Transaction fundingTx = Transaction.Parse(fundingTxInfo.FundingTxHex, fundingTxInfo.Network);
            Money fundingOutputValue = fundingTx.Outputs[int.Parse(fundingTxInfo.Vout)].Value;

            Money customMessageTxOutput = createdTx.Outputs.FirstOrDefault(output => output.Value > Money.Zero)?.Value ?? throw new Exception("Didn't create change output. Aborting.");

            return (int)fundingOutputValue.Satoshi - (int)customMessageTxOutput.Satoshi;
        }
    }
}
