using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using SnapShelf.App.ViewModels;
using SnapShelf.App.Views;
using SnapShelf.Core.Services;

namespace SnapShelf.App;

public partial class App : Application
{
    private ShelfWindow? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ShelfPersistenceService persistence = new();
        ShelfViewModel viewModel = new(persistence);

        ShelfWindow window = new(viewModel);
        _window = window;
        window.Activate();

        // A second launch is redirected here by Program.Main; show the shelf instead of starting a duplicate.
        AppInstance.GetCurrent().Activated += (_, _) =>
            window.DispatcherQueue.TryEnqueue(window.ShowForRelaunch);
    }
}
