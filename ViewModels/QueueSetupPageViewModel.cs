namespace Akane.ViewModels;

public sealed class QueueSetupPageViewModel : ViewModelBase
{
    public QueueSetupPageViewModel(PresentationContext presentation)
    {
        Presentation = presentation;
    }

    public PresentationContext Presentation { get; }
}
