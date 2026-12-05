using NBitcoin;
using WriteUpProject.Models;
using WriteUpProject.Services;

namespace WriteUpProject.Tests
{
    public class ValidatorServiceTest
    {
        private static readonly Network Network = Network.TestNet4;
        private static readonly ExtKey MasterKey = new Mnemonic("abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about", Wordlist.English).DeriveExtKey();
        private static readonly string Fingerprint = MasterKey.Neuter().PubKey.GetHDFingerPrint().ToString();
        private static readonly string Tpub = MasterKey.Derive(new KeyPath("84'/1'/0'")).Neuter().ToString(Network);
        private const string DerivationPath = "84'/1'/0'/0/0";

        private static bool ValidateKeyOrigin(string? xpub, string? derivationPath, string? fingerprint) =>
            ValidatorService.ValidateKeyOrigin(new FundingTxInfo(Network, "", "0", xpub, derivationPath, fingerprint));

        [Theory]
        [InlineData(null, null, null)]
        [InlineData("", "", "")]
        [InlineData(" ", " ", " ")]
        public void ValidateKeyOrigin_AcceptsNoKeyOrigin(string? xpub, string? derivationPath, string? fingerprint)
        {
            Assert.True(ValidateKeyOrigin(xpub, derivationPath, fingerprint));
        }

        [Fact]
        public void ValidateKeyOrigin_AcceptsCompleteValidKeyOrigin()
        {
            Assert.True(ValidateKeyOrigin(Tpub, DerivationPath, Fingerprint));
        }

        public static TheoryData<string?, string?, string?> InvalidKeyOrigins => new()
        {
            { Tpub, null, null },
            { Tpub, DerivationPath, "" },
            { null, DerivationPath, Fingerprint },
            { "", "", Fingerprint },
            { MasterKey.Derive(new KeyPath("84'/0'/0'")).Neuter().ToString(Network.Main), DerivationPath, Fingerprint },  // xpub for another network
            { "not an xpub", DerivationPath, Fingerprint },
            { Tpub, "84'/1'/x", Fingerprint },
            { Tpub, DerivationPath, "73c5da" },
            { Tpub, DerivationPath, "not hex!" },
        };

        [Theory]
        [MemberData(nameof(InvalidKeyOrigins))]
        public void ValidateKeyOrigin_RejectsPartialOrMalformedKeyOrigin(string? xpub, string? derivationPath, string? fingerprint)
        {
            Assert.False(ValidateKeyOrigin(xpub, derivationPath, fingerprint));
        }
    }
}
