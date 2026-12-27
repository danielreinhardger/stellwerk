using System.Globalization;

namespace Stellwerk.Common;

/// <summary>Symbols from the font Segoe Fluent Icons.</summary>
public static class Glyphs
{
    // Pages
    public const string Home = "\uE80F", Services = "\uE9F5", Apps = "\uE71D", Updates = "\uE895", Settings = "\uE713";
    public const string Privacy = "\uE72E", History = "\uE81C";

    // Things
    public const string Program = "\uECAA", WindowsService = "\uE912", Cpu = "\uE950", Memory = "\uE964", Shield = "\uEA18";
    public const string Lock = "\uE72E", Globe = "\uE774", Clock = "\uE823", Moon = "\uE708", Restart = "\uE777", Levels = "\uE9E9";
    public const string Power = "\uE7E8", Heart = "\uEB51", Wifi = "\uE701", Printer = "\uE749";

    // States
    public const string Check = "\uE73E", Info = "\uE946", Warning = "\uE7BA", Error = "\uE783", Stop = "\uEE95";

    // Buttons
    public const string Search = "\uE721", Refresh = "\uE72C", Close = "\uE711", Down = "\uE70D", Up = "\uE70E", Right = "\uE76C";

    /// <summary>The lists in Catalog name symbols by their code, such as "E9F5".</summary>
    public static string FromCode(string code) => ((char)int.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString();
}
