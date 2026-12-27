using Stellwerk.Core.Changes;
using Stellwerk.Core.Privacy;
using Stellwerk.Privacy;
using Stellwerk.Tests.Support;

namespace Stellwerk.Tests.Privacy;

/// <summary>Nothing is downloaded and noid-privacy never runs: the release is made up, and so is the operation of that name.</summary>
public sealed class PrivacyModelTests : IDisposable
{
    const string NotChecked = "Not checked yet. The check reads about 700 settings and changes none. Windows asks for approval.";
    readonly TestShell _shell = new(NoidOperation.Id);
    readonly List<ChangeItem> _ran = [];
    readonly PrivacyModel _model;
    Func<string> _download = () => @"C:\cache\noid.zip";

    public PrivacyModelTests()
    {
        _shell.Operation.OnStep = _ran.Add;
        _model = CreateModel();
    }

    public void Dispose() => _shell.Dispose();

    PrivacyModel CreateModel(params NoidCopy[] copies) =>
        new(() => Task.FromResult(_download()), copies, new(_shell.Worker, () => []), _shell.Worker, _shell.Log);

    void Select(params string[] ids)
    {
        foreach (var id in ids) _model.Modules.Single(m => m.Id == id).IsSelected = true;
    }

    [Fact]
    public void Everything_is_offered_and_nothing_is_chosen()
    {
        Assert.Equal(Noid.Modules.Select(m => (m.Id, m.Title, m.What)), _model.Modules.Select(m => (m.Id, m.Title, m.Detail)));
        Assert.Equal(_model.Modules.Count, _model.Modules.Select(m => m.Glyph).Distinct().Count());
        Assert.DoesNotContain(_model.Modules, m => m.IsSelected);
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
        _shell.Operation.OnStep = item => item.Data["verify"] = """{"verified":600,"failed":90,"notChecked":4,"notApplicable":6}""";
        await _model.CheckAsync();
        Assert.Equal(
            "600 in place, 90 not in place, 4 not checked, 6 not applicable. \"Not in place\" includes settings you never asked for.",
            _model.Protection);
        Assert.Equal("Done: Check current protection", _shell.Messages.Title);
        Assert.Contains($"noid-privacy {Noid.Release.Tag} is ready and its checksum matches.", _shell.Log.Lines.Select(l => l.Text));
        Assert.Empty(_shell.Dialog.Asked);
        Assert.Empty(_shell.Journal.Read().Sets);
    }

    [Fact]
    public async Task A_failed_check_does_not_claim_anything()
    {
        _shell.Operation.OnStep = _ => throw new InvalidOperationException("The check ended without a result.");
        await _model.CheckAsync();
        Assert.Equal(NotChecked, _model.Protection);
        Assert.Equal("Check current protection: not done", _shell.Messages.Title);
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
