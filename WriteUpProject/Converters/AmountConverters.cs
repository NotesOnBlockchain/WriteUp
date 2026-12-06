using Avalonia.Data.Converters;
using NBitcoin;
using System.Globalization;

namespace WriteUpProject.Converters;

public static class AmountConverters
{
    public static readonly IValueConverter Btc = new FuncValueConverter<object?, string>(value =>
        ToMoney(value) is Money amount
            ? $"{amount.ToDecimal(MoneyUnit.BTC).ToString("0.00000000", CultureInfo.InvariantCulture)} BTC"
            : string.Empty);

    public static readonly IValueConverter Sats = new FuncValueConverter<object?, string>(value =>
        ToMoney(value) is Money amount
            ? $"{amount.Satoshi.ToString("N0", CultureInfo.CurrentCulture)} sats"
            : string.Empty);

    private static Money? ToMoney(object? value) => value switch
    {
        Money money => money,
        long satoshis => Money.Satoshis(satoshis),
        int satoshis => Money.Satoshis(satoshis),
        _ => null
    };
}
