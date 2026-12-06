using Avalonia.Data.Converters;
using NBitcoin;
using System.Globalization;
using WriteUpProject.Converters;

namespace WriteUpProject.Tests
{
    public class NetworkConvertersTest
    {
        private static object? Convert(IValueConverter converter, object? value) =>
            converter.Convert(value, typeof(object), null, CultureInfo.InvariantCulture);

        [Theory]
        [InlineData("Main", "Mainnet")]
        [InlineData("Testnet4", "Testnet4")]
        [InlineData("RegTest", "Regtest")]
        public void DisplayName_NamesEachSupportedNetworkByPickerName(string pickerName, string expected)
        {
            Assert.Equal(expected, Convert(NetworkConverters.DisplayName, pickerName));
        }

        [Fact]
        public void DisplayName_AcceptsNetworkObjects()
        {
            Assert.Equal("Mainnet", Convert(NetworkConverters.DisplayName, Network.Main));
            Assert.Equal("Testnet4", Convert(NetworkConverters.DisplayName, Network.TestNet4));
            Assert.Equal("Regtest", Convert(NetworkConverters.DisplayName, Network.RegTest));
        }

        [Fact]
        public void OnlyMainnetIsFlaggedAsMainnet()
        {
            Assert.Equal(true, Convert(NetworkConverters.IsMainnet, "Main"));
            Assert.Equal(true, Convert(NetworkConverters.IsMainnet, Network.Main));
            Assert.Equal(false, Convert(NetworkConverters.IsMainnet, "Testnet4"));
            Assert.Equal(false, Convert(NetworkConverters.IsMainnet, Network.RegTest));
            Assert.Equal(false, Convert(NetworkConverters.IsMainnet, null));
        }

        [Fact]
        public void TestnetAndRegtestAreNotConfused()
        {
            Assert.Equal(true, Convert(NetworkConverters.IsTestnet4, Network.TestNet4));
            Assert.Equal(false, Convert(NetworkConverters.IsTestnet4, Network.RegTest));
            Assert.Equal(true, Convert(NetworkConverters.IsRegtest, "RegTest"));
            Assert.Equal(false, Convert(NetworkConverters.IsRegtest, "Testnet4"));
        }
    }
}
