using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using SIADL.Avalonia.Dialogs;

namespace Tsukasa.Views.Dialogs;

internal sealed class BallotInputDialog : TextInputDialog
{
    public BallotInputDialog() : base("Paste the AniPoint JSON:") // TODO: this is for text wrap. should be upstreamed to SIADL
    {
        Title = "Import AniPoint";

        var input = this.FindControl<TextBox>("InputTextBox")!;
        input.AcceptsReturn = true;
        input.TextWrapping = TextWrapping.Wrap;
        input.MinHeight = 100;
        input.MaxHeight = 250;
        ScrollViewer.SetVerticalScrollBarVisibility(input, ScrollBarVisibility.Auto);

        input.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.Control)
            {
                e.Handled = true;
                Close(input.Text);
            }
        }, RoutingStrategies.Tunnel);
    }
}
