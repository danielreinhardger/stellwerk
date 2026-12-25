using Microsoft.Win32;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Pc;
using Stellwerk.Core.Settings;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Settings;

/// <summary>Works on real registry values, below a key of its own that goes away with each test.</summary>
public class SettingOperationTests : TemporaryFolder
{
    readonly string _root = $@"Software\StellwerkTest-{Guid.NewGuid():N}";

    public override void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        base.Dispose();
    }

    RegistryItem Value(string name, string data, string below = "") => new($@"HKCU\{_root}{below}", name, data);
    static SettingRule Rule(params RegistryItem[] values) => new("test", "Test", "", "", "E713", [.. values], "Good to know.");
    static string Now(SettingRule rule) => SettingOperation.Write(new RegistryValues().Now(rule.Values));

    [Fact]
    public async Task Undo_brings_back_every_kind_of_value_and_removes_what_was_new()
    {
        WriteOneOfEachKind(@"\Old");
        var rule = Rule(
        [
            .. "dqsemb".Select(name => Value($"{name}", "dword:1", @"\Old")),
            Value("n", "dword:0", @"\New\Deep"),
            Value("n", "text:x", @"\Old\Sub"),
        ]);
        var before = Now(rule);
        var journal = new Journal(Folder);
        var engine = new Engine(journal, [new SettingOperation([rule])], elevator: null);

        var set = new ChangeSet { Title = "Test", Items = [SettingOperation.Plan(rule)] };
        await engine.ApplyAsync(set, NoObserver.Instance);
        Assert.Equal((ItemStatus.Done, "Good to know."), (set.Items[0].Status, set.Items[0].Message));
        Assert.Equal(rule.Values.Count, rule.Matching());

        var saved = Assert.Single(journal.Read().Sets);     // as after a restart
        await engine.UndoAsync(saved, NoObserver.Instance);
        Assert.Equal(ItemStatus.Undone, saved.Items[0].Status);
        Assert.Equal(before, Now(rule));
        AssertOnlyOldValuesAreLeft();
    }

    void WriteOneOfEachKind(string below)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_root + below);
        key.SetValue("d", -2, RegistryValueKind.DWord);
        key.SetValue("q", 5L, RegistryValueKind.QWord);
        key.SetValue("s", "a: b", RegistryValueKind.String);
        key.SetValue("e", @"%TEMP%\x", RegistryValueKind.ExpandString);
        key.SetValue("m", new[] { "1", "ü\"" }, RegistryValueKind.MultiString);
        key.SetValue("b", new byte[] { 0, 255 }, RegistryValueKind.Binary);
        key.SetValue("other", 1);
    }

    void AssertOnlyOldValuesAreLeft()
    {
        using var root = Registry.CurrentUser.OpenSubKey(_root)!;
        Assert.Equal(["Old"], root.GetSubKeyNames());
        using var old = root.OpenSubKey("Old")!;
        Assert.Equal((0, 7), (old.SubKeyCount, old.ValueCount));
        Assert.Equal(-2, old.GetValue("d"));
        Assert.Equal(@"%TEMP%\x", old.GetValue("e", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(new[] { "1", "ü\"" }, old.GetValue("m"));
        Assert.Equal(new byte[] { 0, 255 }, old.GetValue("b"));
    }

    [Fact]
    public void Undo_keeps_a_new_key_that_something_else_uses_by_now()
    {
        var rule = Rule(Value("n", "dword:1", @"\New"));
        var operation = new SettingOperation([rule]);
        var item = SettingOperation.Plan(rule);
        operation.Prepare([item]);
        operation.Apply(item, NoObserver.Progress(item));
        using (var key = Registry.CurrentUser.OpenSubKey(_root + @"\New", writable: true)!) key.SetValue("theirs", 1);

        operation.Undo(item, NoObserver.Progress(item));
        using var after = Registry.CurrentUser.OpenSubKey(_root + @"\New")!;
        Assert.Equal(["theirs"], after.GetValueNames());
    }

    [Fact]
    public void Approved_helper_reaches_the_users_own_settings_by_user_id()
    {
        var rule = Rule(Value("n", "dword:7"));
        var item = SettingOperation.Plan(rule);
        item.Data["user"] = RegistryValues.Me.ToLowerInvariant();       // written differently, so it takes the route of another account
        new SettingOperation([rule]).Apply(item, NoObserver.Progress(item));
        using var key = Registry.CurrentUser.OpenSubKey(_root)!;
        Assert.Equal(7, key.GetValue("n"));
    }

    [Fact]
    public void The_helper_refuses_a_user_id_that_is_none()
    {
        var rule = Rule(Value("n", "dword:7"));
        var item = SettingOperation.Plan(rule);
        item.Data["user"] = @".DEFAULT\x";
        Assert.Throws<ArgumentException>(() => new SettingOperation([rule]).Apply(item, NoObserver.Progress(item)));
    }

    [Fact]
    public void Values_that_are_not_on_the_list_are_refused()
    {
        var item = SettingOperation.Plan(Rule(Value("n", "dword:7")));
        AssertRefused(new SettingOperation([Rule(Value("other", "dword:7"))]), item);
        AssertRefused(new SettingOperation([Rule(Value("n", "dword:7", @"\Elsewhere"))]), item);
        AssertRefused(new SettingOperation(), item);
        Assert.Null(Registry.CurrentUser.OpenSubKey(_root));
    }

    static void AssertRefused(SettingOperation operation, ChangeItem item)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => operation.Apply(item, NoObserver.Progress(item)));
        Assert.Equal("n is not on Stellwerk's list of settings.", refused.Message);
    }

    [Fact]
    public void Undo_only_removes_keys_that_belong_to_the_setting()
    {
        var rule = Rule(Value("n", "dword:1", @"\Mine"));
        var item = SettingOperation.Plan(rule);
        item.Before = SettingOperation.Write([rule.Values[0] with { Data = null }]);
        item.Data["newKeys"] = System.Text.Json.JsonSerializer.Serialize(new[] { $@"HKCU\{_root}\Mine", $@"HKCU\{_root}\Theirs" });
        foreach (var name in new[] { "Mine", "Theirs" }) Registry.CurrentUser.CreateSubKey($@"{_root}\{name}").Dispose();

        new SettingOperation([rule]).Undo(item, NoObserver.Progress(item));
        using var root = Registry.CurrentUser.OpenSubKey(_root)!;
        Assert.Equal(["Theirs"], root.GetSubKeyNames());
    }

    [Theory]
    [InlineData(@"HKCU\Software\A", false)]
    [InlineData(@"HKCU\Software\Policies\A", true)]
    [InlineData(@"HKLM\Software\A", true)]
    public void Policies_and_settings_of_the_pc_need_approval(string key, bool needsAdmin) =>
        Assert.Equal(needsAdmin, new RegistryItem(key, "n", "dword:1").NeedsAdmin);
}
