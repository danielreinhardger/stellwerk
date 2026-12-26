using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Stellwerk.Shell;

/// <summary>Shows the question of the <see cref="Dialog"/> in front of the window, one at a time.</summary>
sealed class DialogHost
{
    readonly Dialog _dialog;
    readonly FrameworkElement _window;
    ContentDialog? _open;

    public DialogHost(Dialog dialog, FrameworkElement window)
    {
        (_dialog, _window) = (dialog, window);
        dialog.PropertyChanged += (_, _) => FollowAsync();
    }

    async void FollowAsync()
    {
        if (_open is not null)
        {
            _open.Hide();       // the loop below then goes on with the new question, if there is one
            return;
        }
        while (_dialog.Question is { } question)
        {
            _open = Draw(question);
            var answer = await _open.ShowAsync();
            _open = null;
            if (_dialog.Question == question) _dialog.Answer(answer == ContentDialogResult.Primary);
        }
    }

    ContentDialog Draw(Question question)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = _window.XamlRoot,
            RequestedTheme = _window.RequestedTheme,      // follows Windows, unless a picture wants another one
            Title = question.Title,
            Content = new QuestionView(question),
        };
        if (question.IsInfo) dialog.CloseButtonText = question.Button;
        else
        {
            (dialog.PrimaryButtonText, dialog.CloseButtonText) = (question.Button, "Cancel");
            dialog.DefaultButton = ContentDialogButton.Primary;
        }
        return dialog;
    }
}
