using Microsoft.UI.Xaml.Controls;

namespace Stellwerk.Shell;

public sealed partial class QuestionView : UserControl
{
    public QuestionView(Question question)
    {
        Question = question;
        InitializeComponent();
    }

    public Question Question { get; }
}
