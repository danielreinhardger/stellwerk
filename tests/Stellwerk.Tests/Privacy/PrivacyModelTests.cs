using Stellwerk.Common;
using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

/// <summary>Nothing is downloaded and noid-privacy never runs: the release is made up, and so is the operation of that name.</summary>
public sealed class PrivacyModelTests : IDisposable
{
    const string NotChecked = "Not checked yet, so all switches below are off. The check reads about 700 settings and changes none. "
        + "Windows asks for approval.";
    static readonly DateTime Time = new(2026, 12, 27, 21, 7, 19, DateTimeKind.Local);
    readonly TestShell _shell = new(NoidOperation.Id);
    readonly List<ChangeItem> _ran = [];
    readonly PrivacyModel _model;
    Func<string> _download = () => @"C:\cache\noid.zip";
    NoidCheck? _lastCheck;

    public PrivacyModelTests()
    {
        _shell.Operation.OnStep = _ran.Add;
        _model = CreateModel();
    }

    public void Dispose() => _shell.Dispose();

    PrivacyModel CreateModel(params NoidCopy[] copies) =>
        new(() => Task.FromResult(_download()), () => _lastCheck, copies, new(_shell.Worker, () => []), _shell.Worker, _shell.Log);

    /// <summary>Windows AI is in place, the security baseline except for 4 settings, and advanced security by half.</summary>
    static NoidCheck Check(int minutes = 0, string? level = null, params NoidPartCheck[] more) => new(
        Time.AddMinutes(minutes).ToUniversalTime(), level,
        [
            new("AntiAI", 40, [], 0), new("SecurityBaseline", 421, ["A", "B", "C", "D"], 0), new("AdvancedSecurity", 21, ["NetBIOS"], 17),
            .. more,
        ]);

    PrivacyModule Module(string id) => _model.Modules.Single(m => m.Id == id);

    IEnumerable<string> On => _model.Modules.Where(m => m.IsSelected).Select(m => m.Id);

    void Select(params string[] ids)
    {
        foreach (var id in ids) Module(id).IsSelected = true;
    }

    [Fact]
    public void Everything_is_offered_and_nothing_is_chosen()
    {
        Assert.Equal(Noid.Modules.Select(m => (m.Id, m.Title, m.What)), _model.Modules.Select(m => (m.Id, m.Title, m.Detail)));
        Assert.Equal(_model.Modules.Count, _model.Modules.Select(m => m.Glyph).Distinct().Count());
        Assert.All(_model.Modules, m => Assert.True(m is { IsSelected: false, CanSwitch: true, State: "" }));
        Assert.Equal(("MSRecommended", "KEEP", NotChecked), (_model.PrivacyLevel, _model.DnsProvider, _model.Protection));
        Assert.True(_model is { CanCheck: true, CanStart: false, OtherCopies: "" });
    }

    [Fact]
    public void Preview_and_apply_need_a_choice()
    {
        var raised = new List<string?>();
        _model.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        Select("ASR");
        Assert.True(_model.CanStart);
        Assert.Equal([nameof(PrivacyModel.CanStart)], raised);
    }

    [Fact]
    public async Task Nothing_can_be_started_while_something_runs()
    {
        Select("ASR");
        var end = new TaskCompletionSource<Stellwerk.Shell.Message?>();
        var raised = new List<string?>();
        _model.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        var work = _shell.Worker.DoAsync("Something else", () => end.Task);
        Assert.True(_model is { CanCheck: false, CanStart: false });
        Assert.Contains(nameof(PrivacyModel.CanCheck), raised);
        Assert.Contains(nameof(PrivacyModel.CanStart), raised);
        end.SetResult(null);
        await work;
        Assert.True(_model is { CanCheck: true, CanStart: true });
    }

    [Fact]
    public void Copies_the_user_runs_by_hand_are_listed()
    {
        var model = CreateModel(new(@"C:\NoIDPrivacy", "2.2.4", 2), new(@"D:\Tools", "?", 0));
        Assert.Equal(
            """
            You also have noid-privacy 2.2.4 in C:\NoIDPrivacy with 2 backup sessions. Keep that folder: only it can undo what it changed.
            You also have noid-privacy ? in D:\Tools with 0 backup sessions. Keep that folder: only it can undo what it changed.
            """.ReplaceLineEndings("\n"),
            model.OtherCopies);
    }

    [Fact]
    public async Task A_check_needs_no_choice_asks_nothing_and_leaves_no_record()
    {
        _shell.Operation.OnStep = _ => _lastCheck = Check();
        await _model.CheckAsync();
        Assert.Equal("482 of 504 settings are in place. Checked on 27 December at 21:07.", _model.Protection);
        Assert.Equal("Checked current protection", _shell.Messages.Title);
        Assert.Contains($"noid-privacy {Noid.Release.Tag} is ready and its checksum matches.", _shell.Log.Lines.Select(l => l.Text));
        Assert.Empty(_shell.Dialog.Asked);
        Assert.Empty(_shell.Journal.Read().Sets);
    }

    /// <summary>What is complete cannot be switched, because there is nothing to apply and only undo takes it back.</summary>
    [Fact]
    public async Task Switches_show_what_the_last_check_found()
    {
        _lastCheck = Check();
        await _model.LoadAsync();
        Assert.Equal(["AntiAI", "SecurityBaseline"], On);
        Assert.Equal(("In place", Tone.Good, false), StateOf("AntiAI"));
        Assert.Equal(("421 of 425 in place", Tone.Warn, true), StateOf("SecurityBaseline"));
        Assert.Equal(("21 of 39 in place", Tone.None, true), StateOf("AdvancedSecurity"));
        Assert.Equal(("", Tone.None, true), StateOf("ASR"));        // the check did not know it

        (string, Tone, bool) StateOf(string id) => (Module(id).State, Module(id).Tone, Module(id).CanSwitch);
    }

    [Fact]
    public async Task Details_name_what_is_not_in_place()
    {
        Assert.Equal([("In place", "Not known yet. \"Check now\" finds out.")], await FactsAsync("SecurityBaseline"));
        _lastCheck = Check(more: new NoidPartCheck("Privacy", 60, [.. Enumerable.Range(1, 14).Select(i => $"P{i}")], 0));
        await _model.LoadAsync();
        Assert.Equal(["In place", "Turn off"], (await FactsAsync("AntiAI")).Select(fact => fact.Label));
        Assert.Equal([("In place", "421 of 425 settings"), ("Set differently", "A\nB\nC\nD")], await FactsAsync("SecurityBaseline"));
        Assert.Equal("Not known", (await FactsAsync("AdvancedSecurity"))[2].Label);
        Assert.EndsWith("P12\nand 2 more", (await FactsAsync("Privacy"))[1].Text);

        async Task<List<(string Label, string Text)>> FactsAsync(string id)
        {
            var details = Module(id).Details!;
            await details.RefreshAsync();
            return [.. details.Facts!.Select(fact => (fact.Label, fact.Text))];
        }
    }

    [Fact]
    public async Task Only_what_is_missing_is_applied()
    {
        _lastCheck = Check();
        await _model.LoadAsync();
        Select("ASR");
        _shell.Operation.OnStep = _ => _lastCheck = Check(minutes: 5, more: new NoidPartCheck("ASR", 18, [], 0));
        await _model.ApplyAsync();
        Assert.Equal("ASR,SecurityBaseline", Assert.Single(_shell.Journal.Read().Sets).Items[0].Target);
        Assert.Equal(["AntiAI", "ASR", "SecurityBaseline"], On);
        Assert.False(Module("ASR").CanSwitch);
    }

    [Fact]
    public async Task Nothing_is_left_to_do_when_everything_that_is_on_is_complete()
    {
        _lastCheck = Check();
        await _model.LoadAsync();
        Assert.True(_model.CanStart);       // 4 settings are missing
        Module("SecurityBaseline").IsSelected = false;
        Assert.False(_model.CanStart);
    }

    [Fact]
    public async Task Coming_back_to_the_page_keeps_what_was_switched()
    {
        _lastCheck = Check();
        await _model.LoadAsync();
        Select("DNS");
        await _model.LoadAsync();
        Assert.Equal(["AntiAI", "DNS", "SecurityBaseline"], On);
        _lastCheck = Check(minutes: 1);
        await _model.LoadAsync();
        Assert.Equal(["AntiAI", "SecurityBaseline"], On);
    }

    /// <summary>As after an undo whose check did not work.</summary>
    [Fact]
    public async Task Without_a_check_nothing_is_claimed_any_more()
    {
        _lastCheck = Check();
        await _model.LoadAsync();
        _lastCheck = null;
        await _model.LoadAsync();
        Assert.Equal(NotChecked, _model.Protection);
        Assert.All(_model.Modules, m => Assert.True(m is { IsSelected: false, CanSwitch: true, State: "" }));
    }

    /// <summary>A complete part has something to do again when it should be set in another way.</summary>
    [Fact]
    public async Task Another_level_or_provider_can_be_applied_to_what_is_in_place()
    {
        _model.DnsProvider = "Quad9";
        _lastCheck = new(Time, "Strict", [new("Privacy", 93, [], 0), new("DNS", 5, [], 0)]);
        await _model.LoadAsync();
        Assert.Equal(("Strict", "KEEP", false), (_model.PrivacyLevel, _model.DnsProvider, _model.CanStart));
        _model.PrivacyLevel = "Paranoid";
        Assert.True(_model.CanStart);
        await _model.PreviewAsync();
        Assert.Equal(("Privacy", "Paranoid"), (_ran[0].Target, _ran[0].Data["privacy"]));
        (_model.PrivacyLevel, _model.DnsProvider) = ("Strict", "Cloudflare");
        await _model.PreviewAsync();
        Assert.Equal(("DNS", "Cloudflare"), (_ran[1].Target, _ran[1].Data["dns"]));
    }

    [Fact]
    public async Task A_level_that_nobody_has_set_up_does_not_replace_the_choice()
    {
        _model.PrivacyLevel = "Strict";
        _model.PrivacyLevel = null!;        // a box that has no choice yet
        _lastCheck = Check(level: "MSRecommended", more: new NoidPartCheck("Privacy", 5, [], 88));
        await _model.LoadAsync();
        Assert.Equal("Strict", _model.PrivacyLevel);
    }

    [Fact]
    public async Task A_failed_check_does_not_claim_anything()
    {
        _shell.Operation.OnStep = _ => throw new InvalidOperationException("The check ended without a result.");
        await _model.CheckAsync();
        Assert.Equal(NotChecked, _model.Protection);
        Assert.Equal("Check current protection did not work", _shell.Messages.Title);
    }

    [Fact]
    public async Task A_preview_runs_with_the_choices_and_leaves_no_record()
    {
        Select("DNS", "ASR");
        (_model.DnsProvider, _model.PrivacyLevel) = ("Quad9", "Strict");
        await _model.PreviewAsync();
        var item = Assert.Single(_ran);
        Assert.Equal(("DNS,ASR", "preview", "Preview only: DNS, ASR"), (item.Target, item.After, item.Label));
        Assert.Equal(("Quad9", "Strict"), (item.Data["dns"], item.Data["privacy"]));
        Assert.Equal(@"C:\cache\noid.zip", item.Data["zip"]);
        Assert.Equal("Done: noid-privacy preview", _shell.Messages.Title);
        Assert.Empty(_shell.Dialog.Asked);
        Assert.Empty(_shell.Journal.Read().Sets);
    }

    [Fact]
    public async Task Apply_asks_first_and_can_be_undone()
    {
        Select("ASR");
        await _model.ApplyAsync();
        var question = Assert.Single(_shell.Dialog.Asked);
        Assert.Equal(("Apply noid-privacy?", "Apply", false), (question.Title, question.Button, question.IsInfo));
        Assert.Equal(
            "Windows asks for approval. This can take several minutes and may need a restart. "
                + "Apps, games or network shares can behave differently afterwards. Undo is under History.",
            question.Text);
        Assert.Equal(["Attack surface reduction"], question.Lines.Select(line => line.Title));
        var changes = Assert.Single(_shell.Journal.Read().Sets);
        Assert.Equal(("Privacy", "Apply noid-privacy", true), (changes.Area, changes.Title, changes.CanUndo));
        Assert.Equal(("ASR", "apply", "noid-privacy: ASR"), (changes.Items[0].Target, changes.Items[0].After, changes.Items[0].Label));
    }

    [Fact]
    public async Task Lost_snapshots_are_mentioned_before_windows_ai_is_changed()
    {
        Select("AntiAI");
        _shell.Dialog.Answer = false;
        await _model.ApplyAsync();
        Assert.EndsWith("Undo is under History. Deleted Recall snapshots cannot be brought back.", _shell.Dialog.Asked[0].Text);
        Assert.Empty(_ran);
        Assert.Empty(_shell.Journal.Read().Sets);
    }

    [Fact]
    public async Task What_is_switched_during_the_download_does_not_count()
    {
        Select("ASR");
        var download = _download;
        _download = () =>
        {
            Select("DNS");
            return download();
        };
        await _model.ApplyAsync();
        Assert.Equal(["Attack surface reduction"], _shell.Dialog.Asked[0].Lines.Select(line => line.Title));
        Assert.Equal("ASR", Assert.Single(_ran).Target);
    }

    [Fact]
    public async Task Without_the_release_nothing_happens()
    {
        Select("ASR");
        _download = () => throw new InvalidOperationException("No network");
        await _model.ApplyAsync();
        await _model.PreviewAsync();
        await _model.CheckAsync();
        Assert.Equal(("Getting noid-privacy did not work", "No network"), (_shell.Messages.Title, _shell.Messages.Text));
        Assert.Empty(_shell.Dialog.Asked);
        Assert.Empty(_ran);
    }
}
