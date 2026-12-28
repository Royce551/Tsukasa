namespace Tsukasa.ViewModels;

public sealed partial class QueueSetupPageViewModel : ViewModelBase
{
    public QueueSetupPageViewModel(PresentationContext presentation)
    {
        Presentation = presentation;
    }

    public PresentationContext Presentation { get; }
}
