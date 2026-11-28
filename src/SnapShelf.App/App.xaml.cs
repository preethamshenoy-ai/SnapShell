using Microsoft.UI.Xaml;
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

        _window = new ShelfWindow(viewModel);
        _window.Activate();
    }
}
