using Akane.Models;

namespace Akane.ViewModels;

public sealed class TransitionPageViewModel : ViewModelBase
{
    public TransitionPageViewModel(PresentationContext presentation, Transition transition)
    {
        Presentation = presentation;
        Transition = transition;
    }

    public PresentationContext Presentation { get; }

    public Transition Transition { get; }
}
