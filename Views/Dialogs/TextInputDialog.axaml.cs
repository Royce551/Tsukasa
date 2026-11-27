using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Tsukasa.Views.Dialogs;

public partial class TextInputDialog : Window
{
    public TextInputDialog()
    {
        InitializeComponent();
        Opened += (_, _) => InputTextBox.Focus();
    }

    public TextInputDialog(string prompt, string? initialText = null) : this()
    {
        PromptTextBlock.Text = prompt;
        InputTextBox.Text = initialText;
    }

    private void ConfirmClicked(object? sender, RoutedEventArgs e)
    {
        Close(InputTextBox.Text);
    }

    private void CancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }
}
