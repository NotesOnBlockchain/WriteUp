using NBitcoin;
using WriteUpProject.Crypto;
using WriteUpProject.Models;

namespace WriteUpProject.Tests
{
    public class CryptoHelperTest
    {
        private static readonly Network TestNet4 = Network.TestNet4;
        public Network Network = TestNet4;
        public const string CustomMessage = "Test Message!";
        [Fact]
        public void CanBuildAndSignTX()
        {
            Mnemonic mnemonic = new Mnemonic("abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about", Wordlist.English);
            ExtKey masterKey = mnemonic.DeriveExtKey();

            HDFingerprint fingerprint = masterKey.Neuter().PubKey.GetHDFingerPrint();
            KeyPath path = new KeyPath("84'/1'/0'/0/0");

            ExtPubKey xpub = masterKey.Derive(new KeyPath("84'/1'/0'")).Neuter();
            string tpub = xpub.ToString(Network);

            BitcoinAddress changeAddress = xpub.Derive(new KeyPath("0/1")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
            double feeRate = 2.0;
            var fundingTXHex = "02000000000101639956e90940f67c2ba35907f3455fa5ed897bb43acc2c5f0f9386edddf4b7d80000000000fdffffff02b2118594000000001600148aa0a82d2f20d82256145b0a2e771828d7d5b9b3b325050000000000160014d0c4a3ef09e997b6e99e397e518fe3e41a118ca10140849007326d673eaf5ae263312ce79dfcbfef72a1be92be500ce4387bc48e9de224e31d1cb5790160c3f36dbaed74b970741c49d2c142f1c4a5244530a18ec34d10cb0100";
            int vout = 1;
            var fundingPart = new FundingTxInfo(Network, fundingTXHex, vout.ToString(), tpub, path.ToString(), fingerprint.ToString());
            var outputPart = new OutputSideTxInfo(changeAddress.ToString(), feeRate.ToString(), CustomMessage);

            // Build PSBT
            PSBT psbt = Helper.BuildTx(fundingPart, outputPart);

            // Sign and finalize
            ExtKey childExtKey = masterKey.Derive(path);
            Key signingKey = childExtKey.PrivateKey;
            psbt.SignWithKeys(signingKey);
            psbt.Finalize();
        }

        // Funding tx whose output 1 pays to the P2WPKH key at m/84'/1'/0'/0/0 of the "abandon ... about" mnemonic.
        private const string FundingTxHexPayingTo84h1h0h00 = "02000000000101639956e90940f67c2ba35907f3455fa5ed897bb43acc2c5f0f9386edddf4b7d80000000000fdffffff02b2118594000000001600148aa0a82d2f20d82256145b0a2e771828d7d5b9b3b325050000000000160014d0c4a3ef09e997b6e99e397e518fe3e41a118ca10140849007326d673eaf5ae263312ce79dfcbfef72a1be92be500ce4387bc48e9de224e31d1cb5790160c3f36dbaed74b970741c49d2c142f1c4a5244530a18ec34d10cb0100";
        private const string SpendingKeyPath = "84'/1'/0'/0/0";
        private static readonly ExtKey MasterKey = new Mnemonic("abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about", Wordlist.English).DeriveExtKey();
        private static readonly HDFingerprint MasterFingerprint = MasterKey.Neuter().PubKey.GetHDFingerPrint();
        private static readonly ExtPubKey AccountXpub = MasterKey.Derive(new KeyPath("84'/1'/0'")).Neuter();

        private PSBT BuildKeyOriginPsbt(ExtPubKey xpub, string derivationPath, string fundingTxHex = FundingTxHexPayingTo84h1h0h00, int vout = 1)
        {
            BitcoinAddress changeAddress = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
            var fundingPart = new FundingTxInfo(Network, fundingTxHex, vout.ToString(), xpub.ToString(Network), derivationPath, MasterFingerprint.ToString());
            var outputPart = new OutputSideTxInfo(changeAddress.ToString(), "2", CustomMessage);
            return Helper.BuildTx(fundingPart, outputPart);
        }

        [Fact]
        public void BuildTx_RecordsKeyOriginOfTheKeyThatControlsTheFundingOutput()
        {
            PSBT psbt = BuildKeyOriginPsbt(AccountXpub, SpendingKeyPath);

            var keyOrigin = Assert.Single(psbt.Inputs[0].HDKeyPaths);
            Assert.Equal(MasterKey.Derive(new KeyPath(SpendingKeyPath)).Neuter().PubKey, keyOrigin.Key);
            Assert.Equal(new RootedKeyPath(MasterFingerprint, new KeyPath(SpendingKeyPath)), keyOrigin.Value);
        }

        [Fact]
        public void BuildTx_PsbtCanBeSignedByAWalletThatLocatesItsKeyThroughKeyOrigin()
        {
            PSBT psbt = BuildKeyOriginPsbt(AccountXpub, SpendingKeyPath);

            // Like a hardware wallet, SignAll only finds the signing key via the PSBT's key-origin data.
            psbt.SignAll(ScriptPubKeyType.Segwit, MasterKey);
            psbt.Finalize();

            Assert.True(psbt.IsAllFinalized());
        }

        [Fact]
        public void BuildTx_AcceptsXpubAtTheSpendingKeyItself()
        {
            ExtPubKey spendingXpub = MasterKey.Derive(new KeyPath(SpendingKeyPath)).Neuter();

            PSBT psbt = BuildKeyOriginPsbt(spendingXpub, SpendingKeyPath);

            Assert.Equal(spendingXpub.PubKey, Assert.Single(psbt.Inputs[0].HDKeyPaths).Key);
        }

        [Theory]
        [InlineData("84'/1'/0'/0/5")]   // derivable from the xpub, but not the key of the funding output
        [InlineData("84'/1'/1'/0/0")]   // the xpub (account 0') is not on this path
        [InlineData("84'/1'/0'/0'/0")]  // hardened step below the xpub cannot be derived from a public key
        [InlineData("84'/1'")]          // shorter than the xpub's depth
        public void BuildTx_RejectsDerivationPathThatDoesNotLeadFromTheXpubToTheFundingKey(string derivationPath)
        {
            Assert.Throws<ArgumentException>(() => BuildKeyOriginPsbt(AccountXpub, derivationPath));
        }

        private const string TaprootKeyPath = "86'/1'/0'/0/0";
        private static readonly ExtPubKey TaprootAccountXpub = MasterKey.Derive(new KeyPath("86'/1'/0'")).Neuter();
        private static readonly PubKey TaprootSpendingPubKey = MasterKey.Derive(new KeyPath(TaprootKeyPath)).Neuter().PubKey;

        private static Transaction FundingTxPaying(Script fundingScript, Network network)
        {
            Transaction fundingTx = network.CreateTransaction();
            fundingTx.Inputs.Add(new TxIn(new OutPoint(uint256.One, 0)));
            fundingTx.Outputs.Add(Money.Satoshis(100_000), fundingScript);
            return fundingTx;
        }

        private static Transaction TaprootFundingTx => FundingTxPaying(TaprootSpendingPubKey.GetScriptPubKey(ScriptPubKeyType.TaprootBIP86), TestNet4);

        [Fact]
        public void BuildTx_RecordsTaprootKeyOriginWhereTaprootSignersLookForIt()
        {
            PSBT exported = PSBT.Parse(BuildKeyOriginPsbt(TaprootAccountXpub, TaprootKeyPath, TaprootFundingTx.ToHex(), vout: 0).ToBase64(), Network);

            PSBTInput input = exported.Inputs[0];
            Assert.Equal(TaprootSpendingPubKey.TaprootInternalKey.ToString(), input.TaprootInternalKey?.ToString());
            var keyOrigin = Assert.Single(input.HDTaprootKeyPaths);
            Assert.Equal(TaprootSpendingPubKey.TaprootInternalKey.AsTaprootPubKey().ToString(), keyOrigin.Key.ToString());
            Assert.Equal(new RootedKeyPath(MasterFingerprint, new KeyPath(TaprootKeyPath)), keyOrigin.Value.RootedKeyPath);
            Assert.Empty(keyOrigin.Value.LeafHashes);
            Assert.Empty(input.HDKeyPaths);
        }

        [Fact]
        public void BuildTx_TaprootPsbtCanBeSignedByAWalletThatLocatesItsKeyThroughKeyOrigin()
        {
            Transaction fundingTx = TaprootFundingTx;
            PSBT psbt = BuildKeyOriginPsbt(TaprootAccountXpub, TaprootKeyPath, fundingTx.ToHex(), vout: 0);

            psbt.SignAll(ScriptPubKeyType.TaprootBIP86, MasterKey);
            psbt.Finalize();

            TransactionBuilder verifier = Network.CreateTransactionBuilder();
            verifier.AddCoins(new Coin(fundingTx, 0u));
            Assert.True(verifier.Verify(psbt.ExtractTransaction(), out NBitcoin.Policy.TransactionPolicyError[] errors), string.Join("; ", errors.Select(error => error.ToString())));
        }

        [Fact]
        public void BuildTx_TaprootKeyOriginMatchesTheBip86TestVector()
        {
            // BIP86 test vector: m/86'/0'/0'/0/0 of the "abandon ... about" mnemonic.
            const string Bip86Address = "bc1p5cyxnuxmeuwuvkwfem96lqzszd02n6xdcjrs20cac6yqjjwudpxqkedrcr";
            const string Bip86InternalKey = "cc8a4bc64d897bddc5fbc2f670f7a8ba0b386779106cf1223c6fc5d7cd6fc115";
            Network mainnet = Network.Main;
            Transaction fundingTx = FundingTxPaying(BitcoinAddress.Create(Bip86Address, mainnet).ScriptPubKey, mainnet);
            string accountXpub = MasterKey.Derive(new KeyPath("86'/0'/0'")).Neuter().ToString(mainnet);
            var fundingPart = new FundingTxInfo(mainnet, fundingTx.ToHex(), "0", accountXpub, "86'/0'/0'/0/0", MasterFingerprint.ToString());

            PSBT psbt = Helper.BuildTx(fundingPart, new OutputSideTxInfo(Bip86Address, "2", CustomMessage));

            Assert.Equal(Bip86InternalKey, psbt.Inputs[0].TaprootInternalKey?.ToString());
        }

        private static readonly OutPoint DummyFundingOutPoint = new(uint256.One, 0);
        private static readonly Key SpendingKey = MasterKey.Derive(new KeyPath(SpendingKeyPath)).PrivateKey;
        private static readonly Script P2wpkhChangeScript = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetScriptPubKey(ScriptPubKeyType.Segwit);
        private static readonly Script OpReturnScript = TxNullDataTemplate.Instance.GenerateScriptPubKey(System.Text.Encoding.UTF8.GetBytes(CustomMessage));
        private static readonly FeeRate TenSatPerVByte = new(10m);

        private Money CalcChange(Money inputAmount, Script? fundingScript = null)
        {
            var fundingCoin = new Coin(DummyFundingOutPoint, new TxOut(inputAmount, fundingScript ?? SpendingKey.PubKey.GetScriptPubKey(ScriptPubKeyType.Segwit)));
            return Helper.CalcChangeForSelfSpend(Network, fundingCoin, P2wpkhChangeScript, OpReturnScript, TenSatPerVByte);
        }

        private Money FeeAtTenSatPerVByte()
        {
            Money largeInput = Money.Coins(1m);
            return largeInput - CalcChange(largeInput);
        }

        [Fact]
        public void CalcChange_AcceptsChangeExactlyAtTheDustThreshold()
        {
            Money dustThreshold = new TxOut(Money.Zero, P2wpkhChangeScript).GetDustThreshold();

            Money change = CalcChange(FeeAtTenSatPerVByte() + dustThreshold);

            Assert.Equal(dustThreshold, change);
        }

        [Fact]
        public void CalcChange_RejectsChangeBelowTheDustThreshold()
        {
            Money dustThreshold = new TxOut(Money.Zero, P2wpkhChangeScript).GetDustThreshold();

            var exception = Assert.Throws<OutputTooSmallException>(() => CalcChange(FeeAtTenSatPerVByte() + dustThreshold - Money.Satoshis(1)));

            Assert.Equal(Money.Satoshis(1), exception.Missing);
        }

        [Theory]
        [InlineData(0)]     // input exactly pays the fee, leaving no change
        [InlineData(-1)]    // input is one satoshi short of the fee
        public void CalcChange_RejectsInputThatDoesNotCoverTheFee(long satoshisAboveFee)
        {
            Money inputAmount = FeeAtTenSatPerVByte() + Money.Satoshis(satoshisAboveFee);

            Assert.Throws<NotEnoughFundsException>(() => CalcChange(inputAmount));
        }

        [Fact]
        public void BuildTx_RejectsFeeRateThatWouldMakeTheChangeNegative()
        {
            BitcoinAddress changeAddress = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
            var fundingPart = new FundingTxInfo(Network, FundingTxHexPayingTo84h1h0h00, "1", null, null, null);
            var outputPart = new OutputSideTxInfo(changeAddress.ToString(), "10000", CustomMessage);

            Assert.Throws<NotEnoughFundsException>(() => Helper.BuildTx(fundingPart, outputPart));
        }

        private Transaction FundingTxPayingSpendingKey(ScriptPubKeyType scriptType)
        {
            Transaction fundingTx = Network.CreateTransaction();
            fundingTx.Inputs.Add(new TxIn(DummyFundingOutPoint));
            fundingTx.Outputs.Add(Money.Satoshis(100_000), SpendingKey.PubKey.GetScriptPubKey(scriptType));
            return fundingTx;
        }

        private PSBT BuildWithoutKeyOrigin(Transaction fundingTx)
        {
            BitcoinAddress changeAddress = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
            var fundingPart = new FundingTxInfo(Network, fundingTx.ToHex(), "0", null, null, null);
            var outputPart = new OutputSideTxInfo(changeAddress.ToString(), "10", CustomMessage);
            return Helper.BuildTx(fundingPart, outputPart);
        }

        [Theory]
        [InlineData(ScriptPubKeyType.Segwit, true)]
        [InlineData(ScriptPubKeyType.Legacy, false)]
        [InlineData(ScriptPubKeyType.TaprootBIP86, true)]
        public void BuildTx_ExportedPsbtCarriesTheFundingUtxoData(ScriptPubKeyType fundingScriptType, bool isSegwit)
        {
            Transaction fundingTx = FundingTxPayingSpendingKey(fundingScriptType);

            PSBT exported = PSBT.Parse(BuildWithoutKeyOrigin(fundingTx).ToBase64(), Network);

            PSBTInput input = exported.Inputs[0];
            Assert.Equal(fundingTx.GetHash(), input.NonWitnessUtxo?.GetHash());
            Assert.Equal(isSegwit ? fundingTx.Outputs[0].ToBytes() : null, input.WitnessUtxo?.ToBytes());
            Assert.True(exported.TryGetFee(out Money fee));
            Assert.Equal(fundingTx.Outputs[0].Value - exported.GetGlobalTransaction().Outputs.Sum(output => output.Value), fee);
        }

        [Fact]
        public void BuildTx_ExportedKeyOriginPsbtCarriesBothFundingUtxoFields()
        {
            Transaction fundingTx = Transaction.Parse(FundingTxHexPayingTo84h1h0h00, Network);

            PSBT exported = PSBT.Parse(BuildKeyOriginPsbt(AccountXpub, SpendingKeyPath).ToBase64(), Network);

            Assert.Equal(fundingTx.GetHash(), exported.Inputs[0].NonWitnessUtxo?.GetHash());
            Assert.Equal(fundingTx.Outputs[1].ToBytes(), exported.Inputs[0].WitnessUtxo?.ToBytes());
        }

        [Theory]
        [InlineData(ScriptPubKeyType.Segwit)]
        [InlineData(ScriptPubKeyType.Legacy)]
        [InlineData(ScriptPubKeyType.TaprootBIP86)]
        public void BuildTx_SignedTransactionPaysAtLeastTheRequestedFeeRate(ScriptPubKeyType fundingScriptType)
        {
            Transaction fundingTx = FundingTxPayingSpendingKey(fundingScriptType);

            PSBT psbt = BuildWithoutKeyOrigin(fundingTx);
            psbt.SignWithKeys(SpendingKey);
            psbt.Finalize();
            Transaction signedTx = psbt.ExtractTransaction();

            Money paidFee = fundingTx.Outputs[0].Value - signedTx.Outputs.Sum(output => output.Value);
            int signedVirtualSize = signedTx.GetVirtualSize();
            Assert.InRange(paidFee, TenSatPerVByte.GetFee(signedVirtualSize), TenSatPerVByte.GetFee(signedVirtualSize + 1));
        }

        public static TheoryData<Script> UnsupportedFundingScripts => new()
        {
            SpendingKey.PubKey.GetScriptPubKey(ScriptPubKeyType.SegwitP2SH),
            SpendingKey.PubKey.ScriptPubKey.WitHash.ScriptPubKey,
            SpendingKey.PubKey.ScriptPubKey,
        };

        [Theory]
        [MemberData(nameof(UnsupportedFundingScripts))]
        public void CalcChange_RejectsFundingScriptWhoseSpendingSizeCannotBeEstimated(Script fundingScript)
        {
            Assert.Throws<NotSupportedException>(() => CalcChange(Money.Satoshis(100_000), fundingScript));
        }

        [Theory]
        [InlineData("2", 2)]
        [InlineData("2.5", 2.5)]
        [InlineData("2,5", 2.5)]
        [InlineData(" 2.5 ", 2.5)]
        [InlineData("0.1", 0.1)]
        [InlineData("0,001", 0.001)]
        [InlineData("2.125", 2.125)]
        [InlineData("999999999", 999999999)]
        public void TryParseFeeRate_AcceptsDotOrCommaAsDecimalSeparator(string text, double expectedSatoshiPerVByte)
        {
            Assert.True(Helper.TryParseFeeRate(text, out FeeRate? feeRate));
            Assert.Equal((decimal)expectedSatoshiPerVByte, feeRate.SatoshiPerByte);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("0")]
        [InlineData("0.000")]
        [InlineData("-1")]
        [InlineData("+1")]
        [InlineData("1,000.5")]     // thousands separators are not accepted
        [InlineData("1.000,5")]
        [InlineData("1 000")]
        [InlineData("2.0005")]      // finer than FeeRate's 0.001 sat/vB precision would be silently truncated
        [InlineData("1e3")]
        [InlineData("2.")]
        [InlineData(".5")]
        [InlineData("abc")]
        [InlineData("２")]      // full-width digit 2
        [InlineData("1000000000")]
        public void TryParseFeeRate_RejectsAmbiguousOrOutOfRangeInput(string? text)
        {
            Assert.False(Helper.TryParseFeeRate(text, out _));
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("hu-HU")]
        public void TryParseFeeRate_DoesNotDependOnTheSystemCulture(string cultureName)
        {
            System.Globalization.CultureInfo originalCulture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(cultureName);

                Assert.True(Helper.TryParseFeeRate("2,5", out FeeRate? withComma));
                Assert.True(Helper.TryParseFeeRate("2.5", out FeeRate? withDot));
                Assert.Equal(2.5m, withComma.SatoshiPerByte);
                Assert.Equal(2.5m, withDot.SatoshiPerByte);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Fact]
        public void BuildTx_ReadsCommaFeeRateAsDecimalNotAsThousandsSeparator()
        {
            System.Globalization.CultureInfo originalCulture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("en-US");
                BitcoinAddress changeAddress = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
                var fundingPart = new FundingTxInfo(Network, FundingTxHexPayingTo84h1h0h00, "1", null, null, null);

                PSBT withComma = Helper.BuildTx(fundingPart, new OutputSideTxInfo(changeAddress.ToString(), "2,5", CustomMessage));
                PSBT withDot = Helper.BuildTx(fundingPart, new OutputSideTxInfo(changeAddress.ToString(), "2.5", CustomMessage));

                Assert.Equal(withDot.GetGlobalTransaction().Outputs[0].Value, withComma.GetGlobalTransaction().Outputs[0].Value);
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = originalCulture;
            }
        }

        [Fact]
        public void BuildTx_RejectsInvalidFeeRate()
        {
            BitcoinAddress changeAddress = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
            var fundingPart = new FundingTxInfo(Network, FundingTxHexPayingTo84h1h0h00, "1", null, null, null);

            Assert.Throws<ArgumentException>(() => Helper.BuildTx(fundingPart, new OutputSideTxInfo(changeAddress.ToString(), "0", CustomMessage)));
        }

        private PSBT BuildWithKeyOriginFields(string? xpub, string? derivationPath, string? fingerprint)
        {
            BitcoinAddress changeAddress = AccountXpub.Derive(new KeyPath("1/0")).PubKey.GetAddress(ScriptPubKeyType.Segwit, Network);
            var fundingPart = new FundingTxInfo(Network, FundingTxHexPayingTo84h1h0h00, "1", xpub, derivationPath, fingerprint);
            return Helper.BuildTx(fundingPart, new OutputSideTxInfo(changeAddress.ToString(), "2", CustomMessage));
        }

        [Theory]
        [InlineData("", "", "")]        // what text boxes hold after being typed in and cleared
        [InlineData(" ", "\t", " ")]
        [InlineData(null, "", null)]
        public void BuildTx_TreatsEmptyKeyOriginFieldsAsNotProvided(string? xpub, string? derivationPath, string? fingerprint)
        {
            PSBT psbt = BuildWithKeyOriginFields(xpub, derivationPath, fingerprint);

            Assert.Empty(psbt.Inputs[0].HDKeyPaths);
        }

        public static TheoryData<string?, string?, string?> PartialKeyOriginFields => new()
        {
            { AccountXpub.ToString(TestNet4), null, null },
            { AccountXpub.ToString(TestNet4), SpendingKeyPath, null },
            { AccountXpub.ToString(TestNet4), SpendingKeyPath, "" },
            { AccountXpub.ToString(TestNet4), null, MasterFingerprint.ToString() },
            { null, SpendingKeyPath, MasterFingerprint.ToString() },
            { "", "", MasterFingerprint.ToString() },
        };

        [Theory]
        [MemberData(nameof(PartialKeyOriginFields))]
        public void BuildTx_RejectsPartialKeyOriginInsteadOfSilentlyDroppingIt(string? xpub, string? derivationPath, string? fingerprint)
        {
            Assert.Throws<ArgumentException>(() => BuildWithKeyOriginFields(xpub, derivationPath, fingerprint));
        }

        private FundingTxInfo FundingInfo(string fundingTxHex, string vout, string? derivationPath) =>
            derivationPath is null
                ? new FundingTxInfo(Network, fundingTxHex, vout, null, null, null)
                : new FundingTxInfo(Network, fundingTxHex, vout, AccountXpub.ToString(Network), derivationPath, MasterFingerprint.ToString());

        [Theory]
        [InlineData(null)]
        [InlineData(SpendingKeyPath)]
        public void CheckFundingInput_AcceptsSpendableFundingOutput(string? derivationPath)
        {
            Assert.Null(Helper.CheckFundingInput(FundingInfo(FundingTxHexPayingTo84h1h0h00, "1", derivationPath)));
        }

        [Fact]
        public void CheckFundingInput_ReportsInvalidFundingTransaction()
        {
            FundingInputProblem? problem = Helper.CheckFundingInput(FundingInfo("02000000zz", "0", null));

            Assert.Equal(new FundingInputProblem(FundingInputField.FundingTransaction, "The funding transaction is not a valid raw transaction in hex."), problem);
        }

        [Fact]
        public void CheckFundingInput_ReportsOutputIndexOutsideTheFundingTransaction()
        {
            FundingInputProblem? problem = Helper.CheckFundingInput(FundingInfo(FundingTxHexPayingTo84h1h0h00, "2", null));

            Assert.Equal(new FundingInputProblem(FundingInputField.OutputIndex, "The funding transaction has 2 outputs, numbered 0 to 1."), problem);
        }

        [Fact]
        public void CheckFundingInput_ReportsUnsupportedFundingScriptAgainstTheOutputIndex()
        {
            Transaction p2shFundingTx = FundingTxPayingSpendingKey(ScriptPubKeyType.SegwitP2SH);

            FundingInputProblem? problem = Helper.CheckFundingInput(FundingInfo(p2shFundingTx.ToHex(), "0", null));

            Assert.Equal(FundingInputField.OutputIndex, problem?.Field);
            Assert.True(problem?.IsUnsupported);
        }

        private static FundingTxInfo TaprootFundingInfo(Transaction fundingTx, string derivationPath) =>
            new(Network.TestNet4, fundingTx.ToHex(), "0", TaprootAccountXpub.ToString(Network.TestNet4), derivationPath, MasterFingerprint.ToString());

        [Fact]
        public void CheckFundingInput_AcceptsKeyOriginForBip86TaprootOutput()
        {
            Assert.Null(Helper.CheckFundingInput(TaprootFundingInfo(TaprootFundingTx, TaprootKeyPath)));
        }

        public static TheoryData<string, Script> TaprootOutputsTheKeyOriginDoesNotControl => new()
        {
            { "86'/1'/0'/0/1", TaprootSpendingPubKey.GetScriptPubKey(ScriptPubKeyType.TaprootBIP86) },
            // Same internal key, but committing to a script tree: not a BIP86 output.
            { TaprootKeyPath, TaprootSpendingPubKey.TaprootInternalKey.GetTaprootFullPubKey(uint256.One).ScriptPubKey },
        };

        [Theory]
        [MemberData(nameof(TaprootOutputsTheKeyOriginDoesNotControl))]
        public void CheckFundingInput_ExplainsTaprootKeyOriginThatDoesNotControlTheOutput(string derivationPath, Script fundingScript)
        {
            FundingInputProblem? problem = Helper.CheckFundingInput(TaprootFundingInfo(FundingTxPaying(fundingScript, Network.TestNet4), derivationPath));

            Assert.Equal(FundingInputField.KeyOrigin, problem?.Field);
            Assert.EndsWith("Only Taproot outputs without a script tree (BIP86) are supported.", problem?.Message);
        }

        [Theory]
        [InlineData("84'/1'/0'/0/5", "The key derived from the xpub and derivation path does not control this output. Check the xpub, the derivation path and the output index.")]
        [InlineData("84'/1'/1'/0/0", "The xpub is not on the given derivation path.")]
        [InlineData("84'/1'/0'/0'/0", "The derivation path has hardened steps below the xpub, which cannot be derived from a public key.")]
        [InlineData("84'/1'", "The derivation path is shorter than the xpub's depth, so the xpub cannot be on this path.")]
        public void CheckFundingInput_ReportsKeyOriginThatDoesNotLeadToTheFundingKey(string derivationPath, string expectedMessage)
        {
            FundingInputProblem? problem = Helper.CheckFundingInput(FundingInfo(FundingTxHexPayingTo84h1h0h00, "1", derivationPath));

            Assert.Equal(new FundingInputProblem(FundingInputField.KeyOrigin, expectedMessage), problem);
        }

        [Fact]
        public void ReadMessageOutOfTx()
        {
            var tx = Transaction.Parse("0100000001bc49d1eac23063996a981926f4c22b0a18aed8a458fa7f8ff54de8f20483f74d0000000000ffffffff02389d070000000000160014b47d3748ba615d0e3d579a7b54153fa51a5eb7d000000000000000000f6a0d54657374204d6573736167652100000000", Network);
            var opReturnOutput = tx.Outputs[1];

            string message = Crypto.Helper.ExtractMessageFromOutput(opReturnOutput);

            Assert.Equal(CustomMessage, message);
        }
    }
}