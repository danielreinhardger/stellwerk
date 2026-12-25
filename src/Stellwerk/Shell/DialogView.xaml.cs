using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Stellwerk.Common;

namespace Stellwerk.Shell;

/// <summary>
/// The question in front of the window. Its DataContext is the <see cref="Dialog"/>. It is a Grid and not a UserControl, because the
/// content of a hidden UserControl cannot take the focus before its first layout.
/// </summary>
public partial class DialogView : Grid
{
    IInputElement? _focusBefore;

    public DialogView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Dialog.PropertyChanged += (_, _) => ShowQuestion();
    }

    Dialog Dialog => (Dialog)DataContext;

    void ShowQuestion()
    {
        if (Dialog.Question is null)
        {
            Visibility = Visibility.Collapsed;
            _focusBefore?.Focus();
            return;
        }
        if (!IsVisible) _focusBefore = Keyboard.FocusedElement;     // otherwise the focus is in here already
        Visibility = Visibility.Visible;
        Motion.Play(Zoom, ScaleTransform.ScaleXProperty, 1.05, 1, 200);
        Motion.Play(Zoom, ScaleTransform.ScaleYProperty, 1.05, 1, 200);
        Motion.Play(this, OpacityProperty, 0, 1, 120);
        Yes.Focus();
    }

    void OnYes(object sender, RoutedEventArgs e) => Dialog.Answer(true);
    void OnNo(object sender, RoutedEventArgs e) => Dialog.Answer(false);
}
