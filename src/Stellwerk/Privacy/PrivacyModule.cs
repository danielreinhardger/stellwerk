using Stellwerk.Common;
using Stellwerk.Core.Privacy;

namespace Stellwerk.Privacy;

/// <summary>One part of noid-privacy, with its switch.</summary>
public sealed partial class PrivacyModule : Entry
{
    const string Robot = "\uE99A", Server = "\uE968", ShieldWithMark = "\uE730", SolidShield = "\uE83D", Wrench = "\uE90F";
    bool _isSelected;

    public PrivacyModule(NoidModule module)
    {
        Id = module.Id;
        Title = module.Title;
        Detail = module.What;
        Glyph = GlyphOf(module.Id);
    }

    public string Id { get; }
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    static string GlyphOf(string module) => module switch
    {
        "Privacy" => Glyphs.Lock,
        Noid.AntiAI => Robot,
        "EdgeHardening" => Glyphs.Globe,
        "DNS" => Server,
        "ASR" => ShieldWithMark,
        "SecurityBaseline" => SolidShield,
        _ => Wrench,
    };
}
