using NBitcoin;
using System;
using System.Buffers.Text;
using System.Net;
using System.Text;
using WriteUpProject.Crypto;
using WriteUpProject.Models;

namespace WriteUpProject.Services
{
    public static class ValidatorService
    {
        public static int? GetFundingTxOutputCount(string fundingTxHex, Network network)
        {
            return Transaction.TryParse(fundingTxHex, network, out Transaction? fundingTx) ? fundingTx.Outputs.Count : null;
        }

        public static bool ValidateXpub(string xpub, Network network)
        {
            try
            {
                _ = ExtPubKey.Parse(xpub, network);
                return true;
            }
            catch (Exception) 
            {
                return false;
            }   
        }

        public static bool ValidateDerivationPath(string path)
        {
            try
            {
                _ = KeyPath.Parse(path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool ValidateFingerprint(string fingerprint)
        {
            return HDFingerprint.TryParse(fingerprint, out _);
        }

        public static bool ValidateKeyOrigin(FundingTxInfo fundingTxInfo)
        {
            if (fundingTxInfo.HasNoKeyOrigin)
            {
                return true;
            }

            return fundingTxInfo.HasCompleteKeyOrigin
                && ValidateXpub(fundingTxInfo.Xpub, fundingTxInfo.Network)
                && ValidateDerivationPath(fundingTxInfo.DerivationPath)
                && ValidateFingerprint(fundingTxInfo.Fingerprint);
        }

        public static bool ValidateChangeAddress(string changeAddress, Network network) 
        {
            if (Helper.TryParseAddress(changeAddress, network))
            {
                return true;
            }
            return false;
        }

        public static (bool, int) ValidateMessage(string message) 
        {
            int byteLength = Encoding.UTF8.GetBytes(message).Length;

            if (byteLength > 80)
            {
                return (false, byteLength);
            }
            return (true, byteLength);
        }
    }
}
