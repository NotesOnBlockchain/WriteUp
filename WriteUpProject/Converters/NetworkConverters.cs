using Avalonia.Data.Converters;
using NBitcoin;

namespace WriteUpProject.Converters;

public static class NetworkConverters
{
    public static readonly IValueConverter DisplayName = new FuncValueConverter<object?, string>(value => ToNetwork(value) switch
    {
        null => string.Empty,
        var network when network == Network.Main => "Mainnet",
        var network when network == Network.TestNet4 => "Testnet4",
        var network when network == Network.RegTest => "Regtest",
        var network => network.Name
    });

    public static readonly IValueConverter IsMainnet = new FuncValueConverter<object?, bool>(value => ToNetwork(value) == Network.Main);

    public static readonly IValueConverter IsTestnet4 = new FuncValueConverter<object?, bool>(value => ToNetwork(value) == Network.TestNet4);

    public static readonly IValueConverter IsRegtest = new FuncValueConverter<object?, bool>(value => ToNetwork(value) == Network.RegTest);

    private static Network? ToNetwork(object? value) => value switch
    {
        Network network => network,
        string name => Network.GetNetwork(name),
        _ => null
    };
}
