using System.Security.AccessControl;
using System.Security.Principal;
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
        item.Data["user"] = Account.Me.ToLowerInvariant();
        new SettingOperation([rule]).Apply(item, NoObserver.Progress(item));
        using var key = Registry.CurrentUser.OpenSubKey(_root)!;
        Assert.Equal(7, key.GetValue("n"));

        new RegistryValues(Account.Me.ToLowerInvariant()).Write(Value("n", "dword:8"));     // takes the route of another account
        Assert.Equal(8, key.GetValue("n"));
    }

    /// <summary>With an approval, this would otherwise reveal whether a guess about any value is right.</summary>
    [Fact]
    public void Values_that_are_not_on_the_list_are_not_even_read()
    {
        var item = SettingOperation.Plan(Rule(Value("n", "dword:7")));
        Assert.Throws<InvalidOperationException>(() => new SettingOperation([Rule(Value("other", "dword:7"))]).Read(item));
    }

    /// <summary>Undo would refuse it, so it must not be replaced in the first place.</summary>
    [Fact]
    public void A_policy_that_is_no_number_is_left_alone()
    {
        var policy = new RegistryItem(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "dword:1");
        var rule = new SettingRule("test", "Test", "", "", "E713", [policy]);
        var refused = Assert.Throws<InvalidOperationException>(() => new SettingOperation([rule]).Prepare([SettingOperation.Plan(rule)]));
        Assert.Equal("ProductName has a value that Windows does not use there, so nothing was changed.", refused.Message);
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

    [Fact]
    public void Only_the_data_from_the_list_is_set()
    {
        var rule = Rule(Value("n", "dword:1"));
        var item = SettingOperation.Plan(rule);
        item.After = SettingOperation.Write([Value("n", "dword:2")]);
        var refused = Assert.Throws<InvalidOperationException>(() => new SettingOperation([rule]).Apply(item, NoObserver.Progress(item)));
        Assert.Equal("Stellwerk sets other values for \"Test\", so nothing was changed.", refused.Message);

        item.Before = SettingOperation.Write([Value("n", "text:" + new string('x', 5000))]);
        Assert.Throws<InvalidOperationException>(() => new SettingOperation([rule]).Undo(item, NoObserver.Progress(item)));
        Assert.Null(Registry.CurrentUser.OpenSubKey(_root));
    }

    [Fact]
    public void The_helper_refuses_settings_of_another_user()
    {
        var rule = Rule(Value("n", "dword:7"));
        var item = SettingOperation.Plan(rule);
        item.Data["user"] = "S-1-5-21-1-2-3-1001";
        Assert.Throws<InvalidOperationException>(() => new SettingOperation([rule]).Apply(item, NoObserver.Progress(item)));
    }

    /// <summary>Otherwise the values that were set already would stay for good.</summary>
    [Fact]
    public async Task A_change_that_fails_halfway_can_still_be_undone()
    {
        Registry.CurrentUser.CreateSubKey(_root + @"\Locked").Dispose();
        using (var locked = Registry.CurrentUser.OpenSubKey(_root + @"\Locked", RegistryKeyPermissionCheck.ReadWriteSubTree,
            RegistryRights.ChangePermissions | RegistryRights.ReadKey)!)
        {
            var rights = locked.GetAccessControl();
            rights.AddAccessRule(new(new SecurityIdentifier(Account.Me), RegistryRights.SetValue, AccessControlType.Deny));
            locked.SetAccessControl(rights);
        }
        var rule = Rule(Value("n", "dword:1"), Value("n", "dword:1", @"\Locked"));
        var engine = new Engine(new(Folder), [new SettingOperation([rule])], elevator: null);
        var set = new ChangeSet { Items = [SettingOperation.Plan(rule)] };
        await engine.ApplyAsync(set, NoObserver.Instance);
        Assert.Equal((ItemStatus.Pending, 1), (set.Items[0].Status, rule.Matching()));
        Assert.NotNull(set.Items[0].Message);
        Assert.True(set.CanUndo);

        Unlock();
        await engine.UndoAsync(set, NoObserver.Instance);
        Assert.Equal((ItemStatus.Undone, 0), (set.Items[0].Status, rule.Matching()));

        void Unlock()
        {
            using var key = Registry.CurrentUser.OpenSubKey(_root + @"\Locked", RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ChangePermissions | RegistryRights.ReadKey)!;
            var rights = key.GetAccessControl();
            rights.PurgeAccessRules(new SecurityIdentifier(Account.Me));
            rights.AddAccessRule(new(new SecurityIdentifier(Account.Me), RegistryRights.FullControl, AccessControlType.Allow));
            key.SetAccessControl(rights);
        }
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

    /// <summary>This stands between a link in the user's part of the registry and the administrator rights of the helper.</summary>
    [Fact]
    public void Windows_tells_which_key_was_really_opened()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")!;      // CurrentControlSet is such a link
        Assert.Matches(@"^\\REGISTRY\\MACHINE\\SYSTEM\\ControlSet\d{3}\\Services$", RegistryPath.Of(key));
        var refused = Assert.Throws<InvalidOperationException>(() => RegistryPath.MustBe(key, $@"{Account.Me}\Software"));
        Assert.Equal("This registry key is a link to another one, so nothing was changed.", refused.Message);
    }

    [Theory]
    [InlineData(@"HKCU\Software\A", false)]
    [InlineData(@"HKCU\Software\Policies\A", true)]
    [InlineData(@"HKLM\Software\A", true)]
    public void Policies_and_settings_of_the_pc_need_approval(string key, bool needsAdmin) =>
        Assert.Equal(needsAdmin, new RegistryItem(key, "n", "dword:1").NeedsAdmin);
}
