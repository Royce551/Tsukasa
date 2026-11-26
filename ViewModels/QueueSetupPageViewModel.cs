using CommunityToolkit.Mvvm.Input;

namespace Akane.ViewModels;

public sealed partial class QueueSetupPageViewModel : ViewModelBase
{
    public QueueSetupPageViewModel(PresentationContext presentation)
    {
        Presentation = presentation;
    }

    public PresentationContext Presentation { get; }

    [RelayCommand]
    private void NextVideo()
    {
        if (Presentation.Queue.Count > 1)
        {
            Presentation.ShowContent(Presentation.Queue[1]);
        }
    }
}
