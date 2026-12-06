using Avalonia.Data.Converters;
using NBitcoin;
using System.Globalization;
using WriteUpProject.Converters;

namespace WriteUpProject.Tests
{
    public class AmountConvertersTest
    {
        private static object? Convert(IValueConverter converter, object? value) =>
            converter.Convert(value, typeof(object), null, CultureInfo.InvariantCulture);

        [Fact]
        public void Btc_ShowsAllEightDecimalPlaces()
        {
            Assert.Equal("0.00337331 BTC", Convert(AmountConverters.Btc, Money.Satoshis(337_331)));
            Assert.Equal("1.00000000 BTC", Convert(AmountConverters.Btc, Money.Coins(1)));
            Assert.Equal("0.00000000 BTC", Convert(AmountConverters.Btc, Money.Zero));
        }

        [Fact]
        public void Btc_AcceptsSatoshiIntegers()
        {
            Assert.Equal("0.00000362 BTC", Convert(AmountConverters.Btc, 362));
            Assert.Equal("21.00000000 BTC", Convert(AmountConverters.Btc, 2_100_000_000L));
        }

        [Fact]
        public void Sats_GroupsThousands()
        {
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

                Assert.Equal("337,331 sats", Convert(AmountConverters.Sats, Money.Satoshis(337_331)));
                Assert.Equal("362 sats", Convert(AmountConverters.Sats, 362));
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        }

        [Fact]
        public void UnknownValuesShowNothingRatherThanAGuess()
        {
            Assert.Equal(string.Empty, Convert(AmountConverters.Btc, null));
            Assert.Equal(string.Empty, Convert(AmountConverters.Sats, "337331"));
        }
    }
}
