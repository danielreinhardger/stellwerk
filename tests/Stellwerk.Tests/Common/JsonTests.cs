using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Stellwerk.Core.Apps;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Common;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Privacy;
using Stellwerk.Core.Running;
using Stellwerk.Core.Services;
using Stellwerk.Core.Settings;

namespace Stellwerk.Tests.Common;

/// <summary>
/// Files of older versions were written by examining the types while the program ran. What is worked out in advance now has to come out the
/// same, to the byte. These tests have a runtime that can still do it the old way.
/// </summary>
public class JsonTests
{
    static readonly JsonSerializerOptions AsBefore = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    static readonly DateTime Time = new DateTime(2026, 12, 26, 9, 47, 12, DateTimeKind.Local).AddTicks(1234567);

    /// <summary>Everything in it that could be written in more than one way.</summary>
    const string Odd = "Ä → \"b\" <c> & 'd' \\ \t \u2028 😀";

    static readonly ChangeSet Changes = new()
    {
        Time = Time,
        Undone = DateTime.SpecifyKind(Time, DateTimeKind.Utc),
        Title = Odd,
        Items =
        [
            new() { Op = "a", Target = Odd, Before = null, After = "", Status = ItemStatus.Undone, Data = { [Odd] = Odd } },
            .. Enum.GetValues<ItemStatus>().Select(status => new ChangeItem { Status = status, Message = $"{status}" }),
        ],
    };

    static readonly UsageLog.Notes Notes = new()
    {
        Since = Time,
        Uses = { ["svc:a"] = [new(Odd, null, Time, Time), new("", @"C:\b.exe", Time, Time)], ["svc:none"] = [] },
    };

    static readonly NoidRuns.Run Run = new(null, "DNS,Privacy", Time.ToUniversalTime(), [Odd, "b"], End: Time.ToUniversalTime());

    static readonly NoidCheck Check = new(Time.ToUniversalTime(), null, [new("DNS", 3, [Odd, ""], 1)]);

    [Fact]
    public void Files_look_as_before()
    {
        Assert.Equal(JsonSerializer.Serialize(Changes, AsBefore), Json.Write(Changes, ChangesJson.Default.ChangeSet));
        Assert.Equal(JsonSerializer.Serialize(Notes, AsBefore), Json.Write(Notes, RunningJson.Default.Notes));
        Assert.Equal(JsonSerializer.Serialize(Run, AsBefore), Json.Write(Run, PrivacyJson.Default.Run));
        Assert.Equal(JsonSerializer.Serialize(Check, AsBefore), Json.Write(Check, PrivacyJson.Default.NoidCheck));
        var report = new StartReport(Time, [Odd, "service:a"]);
        Assert.Equal(JsonSerializer.Serialize(report, AsBefore), Json.Write(report, RunningJson.Default.StartReport));
        List<string> chosen = [Odd, "program:b"];
        Assert.Equal(JsonSerializer.Serialize(chosen, AsBefore), Json.Write(chosen, RunningJson.Default.ListString));
    }

    [Fact]
    public void Files_are_read_as_they_were_written()
    {
        Same(Changes, ChangesJson.Default.ChangeSet);
        Same(Notes, RunningJson.Default.Notes);
        Same(Run, PrivacyJson.Default.Run);
        Same(Check, PrivacyJson.Default.NoidCheck);

        static void Same<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        {
            var text = Json.Write(value, type);
            Assert.Equal(text, Json.Write(Json.Read(text, type), type));
        }
    }

    /// <summary>Undo compares the values of settings as text, and they are part of its records.</summary>
    [Fact]
    public void Values_inside_a_record_look_as_before()
    {
        string[] several = [Odd, ""];
        Assert.Equal(JsonSerializer.Serialize(several), JsonSerializer.Serialize(several, RegistryJson.Default.StringArray));
        Assert.Equal(JsonSerializer.Serialize(several.ToList()), JsonSerializer.Serialize([.. several], RegistryJson.Default.ListString));
        List<RegistryItem> values = [new(@"HKCU\" + Odd, Odd, null), new(@"HKLM\Software\Policies\A", "", "list:" + Odd)];
        Assert.Equal(JsonSerializer.Serialize(values), SettingOperation.Write(values));
    }

    [Fact]
    public void Lists_are_read_as_before()
    {
        Same("apps.json", AppCatalog.Rules);
        Same("services.json", ServiceCatalog.Default);
        Same("settings.json", SettingCatalog.Rules);
        Same("background.json", ProgramCatalog.Rules);

        static void Same<T>(string name, T now)
        {
            using var file = typeof(Json).Assembly.GetManifestResourceStream(name)!;
            var before = JsonSerializer.Deserialize(file, now!.GetType(), AsBefore);
            Assert.Equal(JsonSerializer.Serialize(before, AsBefore), JsonSerializer.Serialize<object>(now, AsBefore));
        }
    }

    [Theory]
    [InlineData("""{"items":[{"STATUS":"done"}]}""")]     // someone may have edited it
    [InlineData("""{"Items":[{"Status":1}]}""")]
    public void Spelling_does_not_matter(string text) =>
        Assert.Equal(ItemStatus.Done, Assert.Single(Json.Read(text, ChangesJson.Default.ChangeSet).Items).Status);

    [Fact]
    public void Nothing_is_no_record() =>
        Assert.Throws<InvalidDataException>(() => Json.Read("null", ChangesJson.Default.ChangeSet));

    /// <summary>Each part chooses the format of its own context, so one could forget it.</summary>
    [Fact]
    public void Every_part_uses_the_same_format()
    {
        var formats = typeof(Json).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(JsonSerializerContext))).ToList();
        Assert.Contains(typeof(ChangesJson), formats);
        foreach (var format in formats.Where(f => f != typeof(RegistryJson)))
        {
            var options = format.GetCustomAttribute<JsonSourceGenerationOptionsAttribute>();
            Assert.True(options is { WriteIndented: true, PropertyNameCaseInsensitive: true, UseStringEnumConverter: true }, format.Name);
        }
        Assert.Null(typeof(RegistryJson).GetCustomAttribute<JsonSourceGenerationOptionsAttribute>());
    }
}
