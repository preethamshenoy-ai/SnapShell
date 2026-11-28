using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using SnapShelf.App.Interop;
using SnapShelf.App.Services;
using SnapShelf.App.ViewModels;
using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace SnapShelf.App.Views;

public sealed partial class ShelfWindow : Window
{
    private readonly nint _hwnd;
    private readonly AppWindow _appWindow;
    private readonly MouseShakeHook _shakeHook;
    private readonly WindowMessageHooks _msgHooks;
    private readonly ScreenshotWatcherService _screenshotWatcher;
    private bool _isClosingForExit;

    public ShelfViewModel ViewModel { get; }

    public ShelfWindow(ShelfViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        WindowId windowId = Win32Interop.GetWindowIdFromWindow(_hwnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);

        ConfigureWindowChrome();

        _shakeHook = new MouseShakeHook
        {
            Enabled = ViewModel.Settings.ShakeToPopEnabled,
            Sensitivity = ViewModel.Settings.ShakeSensitivity
        };
        _shakeHook.ShakeDetected += OnMouseShakeDetected;
        _shakeHook.Start();

        _msgHooks = new WindowMessageHooks(_hwnd);
        _msgHooks.SetHotkeyEnabled(ViewModel.Settings.GlobalHotkeyEnabled);
        _msgHooks.HotkeyTriggered += () => DispatcherQueue.TryEnqueue(ToggleShelfNearCursor);
        _msgHooks.ClipboardUpdated += () => DispatcherQueue.TryEnqueue(async () => await HandleClipboardUpdateAsync());
        _msgHooks.TrayToggleRequested += () => DispatcherQueue.TryEnqueue(ToggleShelfNearCursor);
        _msgHooks.TraySettingsRequested += () => DispatcherQueue.TryEnqueue(async () =>
        {
            ShowShelfAtCurrentPosition();
            await ShowSettingsDialogAsync();
        });
        _msgHooks.TrayExitRequested += () => DispatcherQueue.TryEnqueue(ExitApplication);

        _screenshotWatcher = new ScreenshotWatcherService(ViewModel.Settings);
        _screenshotWatcher.ScreenshotCaptured += item => DispatcherQueue.TryEnqueue(() =>
        {
            if (!ViewModel.LicenseService.IsProUnlocked) return;
            if (ViewModel.AddPathItem(item.Value, isScreenshot: true))
            {
                ShowShelfNearCursor(null);
            }
        });
        if (ViewModel.Settings.AutoCatchScreenshotsEnabled)
        {
            _screenshotWatcher.StartFolderWatcher();
        }

        ViewModel.Items.CollectionChanged += (_, _) => UpdateEmptyStateVisibility();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        UpdateEmptyStateVisibility();
        UpdateProBadgeVisual();
        UpdatePinVisual();

        Closed += ShelfWindow_Closed;
        _ = ViewModel.InitializeAsync();
    }

    private void ConfigureWindowChrome()
    {
        SystemBackdrop = new MicaBackdrop();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragRegion);

        _appWindow.Resize(new SizeInt32(460, 560));

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsResizable = true;
        }

        var (x, y) = WindowMessageHooks.GetClampedPositionNearCursor(_hwnd, 460, 560);
        _appWindow.Move(new PointInt32(x, y));

        _appWindow.Closing += (_, args) =>
        {
            if (!_isClosingForExit)
            {
                args.Cancel = true;
                _appWindow.Hide();
            }
        };
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ShelfViewModel.IsProUnlocked):
                UpdateProBadgeVisual();
                break;
            case nameof(ShelfViewModel.IsPinned):
                UpdatePinVisual();
                break;
            case nameof(ShelfViewModel.IsQrDropActive):
                QrDropPanel.Visibility = ViewModel.IsQrDropActive ? Visibility.Visible : Visibility.Collapsed;
                break;
            case nameof(ShelfViewModel.QrPngBytes):
                _ = RenderQrImageAsync(ViewModel.QrPngBytes);
                break;
            case nameof(ShelfViewModel.QrDownloadCount):
                QrDownloadsText.Text = $"Downloads: {ViewModel.QrDownloadCount}";
                break;
        }
    }

    private async Task RenderQrImageAsync(byte[]? pngBytes)
    {
        if (pngBytes is null || pngBytes.Length == 0)
        {
            QrCodeImage.Source = null;
            return;
        }

        using InMemoryRandomAccessStream stream = new();
        using DataWriter writer = new(stream);
        writer.WriteBytes(pngBytes);
        await writer.StoreAsync();
        stream.Seek(0);

        BitmapImage bmp = new();
        await bmp.SetSourceAsync(stream);
        QrCodeImage.Source = bmp;
    }

    private void UpdateEmptyStateVisibility()
    {
        bool hasItems = ViewModel.Items.Count > 0;
        EmptyStatePanel.Visibility = hasItems ? Visibility.Collapsed : Visibility.Visible;
        ItemsListView.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateProBadgeVisual()
    {
        if (ViewModel.IsProUnlocked)
        {
            ProBadgeText.Text = "PRO";
            ProBadgeButton.Background = new SolidColorBrush(ColorHelper.FromArgb(255, 16, 124, 16));
            ProBadgeButton.Foreground = new SolidColorBrush(Colors.White);
        }
        else
        {
            ProBadgeText.Text = "FREE • Upgrade $2.99";
            ProBadgeButton.ClearValue(Control.BackgroundProperty);
            ProBadgeButton.ClearValue(Control.ForegroundProperty);
        }
    }

    private void UpdatePinVisual()
    {
        PinIcon.Glyph = ViewModel.IsPinned ? "\uE840" : "\uE718";
        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
        }
    }

    private void OnMouseShakeDetected(POINT cursorPoint)
    {
        DispatcherQueue.TryEnqueue(() => ShowShelfNearCursor(cursorPoint));
    }

    private void ShowShelfNearCursor(POINT? pt)
    {
        int w = _appWindow.Size.Width > 0 ? _appWindow.Size.Width : 460;
        int h = _appWindow.Size.Height > 0 ? _appWindow.Size.Height : 560;
        var (x, y) = WindowMessageHooks.GetClampedPositionNearCursor(_hwnd, w, h, pt);
        _appWindow.Move(new PointInt32(x, y));
        ShowShelfAtCurrentPosition();
    }

    private void ShowShelfAtCurrentPosition()
    {
        _appWindow.Show();
        Activate();
    }

    private void ToggleShelfNearCursor()
    {
        if (_appWindow.IsVisible)
        {
            _appWindow.Hide();
        }
        else
        {
            ShowShelfNearCursor(null);
        }
    }

    private async Task HandleClipboardUpdateAsync()
    {
        if (!ViewModel.Settings.AutoCatchScreenshotsEnabled) return;
        if (!ViewModel.LicenseService.IsProUnlocked) return;
        await _screenshotWatcher.TryCaptureClipboardBitmapAsync();
    }

    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems) ||
            e.DataView.Contains(StandardDataFormats.WebLink) ||
            e.DataView.Contains(StandardDataFormats.Text))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = $"Stage on {ViewModel.ActiveShelf.Name}";
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            IReadOnlyList<IStorageItem> items = await e.DataView.GetStorageItemsAsync();
            foreach (IStorageItem item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.Path))
                {
                    ViewModel.AddPathItem(item.Path);
                }
            }
            return;
        }

        if (e.DataView.Contains(StandardDataFormats.WebLink))
        {
            Uri uri = await e.DataView.GetWebLinkAsync();
            ViewModel.AddUrlOrText(uri.ToString());
            return;
        }

        if (e.DataView.Contains(StandardDataFormats.Text))
        {
            string text = await e.DataView.GetTextAsync();
            ViewModel.AddUrlOrText(text);
        }
    }

    private async void ItemsListView_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        List<ShelfItemViewModel> dragged = e.Items.OfType<ShelfItemViewModel>().ToList();
        await PopulateDataPackageAsync(e.Data, dragged);
    }

    private async void DragAllButton_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        DragOperationDeferral deferral = args.GetDeferral();
        try
        {
            await PopulateDataPackageAsync(args.Data, ViewModel.Items.ToList());
        }
        finally
        {
            deferral.Complete();
        }
    }

    private static async Task PopulateDataPackageAsync(DataPackage data, IReadOnlyList<ShelfItemViewModel> items)
    {
        List<IStorageItem> storageItems = [];
        List<string> textChunks = [];

        foreach (ShelfItemViewModel item in items)
        {
            if (item.IsLocalPath)
            {
                try
                {
                    if (item.Kind == ShelfItemKind.Folder && Directory.Exists(item.Value))
                    {
                        storageItems.Add(await StorageFolder.GetFolderFromPathAsync(item.Value));
                    }
                    else if (File.Exists(item.Value))
                    {
                        storageItems.Add(await StorageFile.GetFileFromPathAsync(item.Value));
                    }
                }
                catch
                {
                    // Skip inaccessible path
                }
            }
            else if (!string.IsNullOrWhiteSpace(item.Value))
            {
                textChunks.Add(item.Value);
            }
        }

        if (storageItems.Count > 0)
        {
            data.SetStorageItems(storageItems);
            data.RequestedOperation = DataPackageOperation.Copy;
        }
        else if (textChunks.Count == 1 && Uri.TryCreate(textChunks[0], UriKind.Absolute, out Uri? uri))
        {
            data.SetWebLink(uri);
            data.SetText(textChunks[0]);
            data.RequestedOperation = DataPackageOperation.Copy;
        }
        else if (textChunks.Count > 0)
        {
            data.SetText(string.Join(Environment.NewLine, textChunks));
            data.RequestedOperation = DataPackageOperation.Copy;
        }
    }

    private async Task<bool> RequireProAsync(ProFeatureKind feature)
    {
        if (ViewModel.LicenseService.IsProUnlocked) return true;
        await ShowProUpgradeDialogAsync(feature);
        return ViewModel.LicenseService.IsProUnlocked;
    }

    private async Task ShowProUpgradeDialogAsync(ProFeatureKind? feature)
    {
        string price = ViewModel.LicenseService.LocalizedPriceLabel;
        var (title, desc) = feature.HasValue
            ? ProLicenseService.DescribeFeature(feature.Value)
            : ($"Unlock SnapShelf Pro ({price})", "One-time lifetime unlock for all 5 offline power engines.");

        StackPanel body = new() { Spacing = 10 };
        body.Children.Add(new TextBlock
        {
            Text = desc,
            TextWrapping = TextWrapping.Wrap
        });

        if (ViewModel.Items.Count > 0)
        {
            body.Children.Add(new TextBlock
            {
                Text = $"Ready to process your {ViewModel.Items.Count} staged item(s) 100% offline.",
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
        }

        body.Children.Add(new TextBlock
        {
            Text = $"Included forever for {price} (no subscription, zero cloud tracking):",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Margin = new Thickness(0, 4, 0, 0)
        });

        string[] bullets =
        [
            "• 1-Click Offline PDF Merge & Shrink (replaces iLovePDF)",
            "• Batch Image Convert (HEIC/PNG/WebP/JPG) & EXIF/GPS Strip",
            "• Local Wi-Fi QR Phone Drop (iPhone & Android, no cables)",
            "• Auto-Catch Windows Screenshots (Win+Shift+S)",
            "• AES-256 Smart ZIP & Persistent Color-Coded Shelves"
        ];
        foreach (string line in bullets)
        {
            body.Children.Add(new TextBlock { Text = line, FontSize = 12, Opacity = 0.85 });
        }

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = title,
            Content = body,
            PrimaryButtonText = $"Unlock Pro — {price}",
            SecondaryButtonText = "Restore Purchase",
            CloseButtonText = "Not Now",
            DefaultButton = ContentDialogButton.Primary
        };

        ContentDialogResult res = await dialog.ShowAsync();
        if (res == ContentDialogResult.Primary)
        {
            ProPurchaseResult purchase = await ViewModel.LicenseService.PurchaseProAsync(_hwnd);
            ViewModel.StatusMessage = purchase.Message;
            ViewModel.SaveState();
        }
        else if (res == ContentDialogResult.Secondary)
        {
            ProPurchaseResult restored = await ViewModel.LicenseService.RestorePurchasesAsync();
            ViewModel.StatusMessage = restored.Message;
            ViewModel.SaveState();
        }
    }

    private async void ProBadgeButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsProUnlocked)
        {
            await ShowSettingsDialogAsync();
        }
        else
        {
            await ShowProUpgradeDialogAsync(null);
        }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetPinned(!ViewModel.IsPinned);
    }

    private void HideToTrayButton_Click(object sender, RoutedEventArgs e)
    {
        _appWindow.Hide();
    }

    private void ShelfTabButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            ViewModel.SelectShelf(id);
        }
    }

    private async void AddShelfButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await RequireProAsync(ProFeatureKind.SmartZipPersistentShelves)) return;

        TextBox nameBox = new() { Header = "Shelf Name", PlaceholderText = "e.g., Invoices or Launch Assets" };
        ComboBox colorBox = new()
        {
            Header = "Color Tag",
            ItemsSource = Enum.GetValues<ShelfColor>(),
            SelectedItem = ShelfColor.Emerald,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        StackPanel panel = new() { Spacing = 10 };
        panel.Children.Add(nameBox);
        panel.Children.Add(colorBox);

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "New Project Shelf",
            Content = panel,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ShelfColor color = colorBox.SelectedItem is ShelfColor c ? c : ShelfColor.OceanBlue;
            ViewModel.AddProjectShelf(nameBox.Text, color);
        }
    }

    private void DeleteShelfButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.DeleteActiveShelf();
    }

    private async void AddFilesButton_Click(object sender, RoutedEventArgs e)
    {
        FileOpenPicker picker = new();
        InitializeWithWindow.Initialize(picker, _hwnd);
        picker.FileTypeFilter.Add("*");
        IReadOnlyList<StorageFile> files = await picker.PickMultipleFilesAsync();
        foreach (StorageFile f in files)
        {
            ViewModel.AddPathItem(f.Path);
        }
    }

    private async void PasteClipboardButton_Click(object sender, RoutedEventArgs e)
    {
        DataPackageView view = Clipboard.GetContent();
        if (view.Contains(StandardDataFormats.StorageItems))
        {
            var items = await view.GetStorageItemsAsync();
            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item.Path)) ViewModel.AddPathItem(item.Path);
            }
        }
        else if (view.Contains(StandardDataFormats.Bitmap))
        {
            await _screenshotWatcher.TryCaptureClipboardBitmapAsync();
        }
        else if (view.Contains(StandardDataFormats.WebLink))
        {
            Uri uri = await view.GetWebLinkAsync();
            ViewModel.AddUrlOrText(uri.ToString());
        }
        else if (view.Contains(StandardDataFormats.Text))
        {
            string txt = await view.GetTextAsync();
            ViewModel.AddUrlOrText(txt);
        }
    }

    private void RemoveItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            ViewModel.RemoveItem(id);
        }
    }

    private void OpenItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            ShelfItemViewModel? item = ViewModel.Items.FirstOrDefault(i => i.Id == id);
            if (item is not null) ViewModel.OpenItem(item);
        }
    }

    private void CopyItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id })
        {
            ShelfItemViewModel? item = ViewModel.Items.FirstOrDefault(i => i.Id == id);
            if (item is null) return;
            DataPackage pkg = new();
            pkg.SetText(item.Value);
            Clipboard.SetContent(pkg);
            ViewModel.StatusMessage = $"Copied {item.Title} to clipboard.";
        }
    }

    private void TryDemoButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.StageSampleDemoFiles();
    }

    private void DismissOnboardingButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.DismissOnboarding();
    }

    private void CloseLastActionBannerButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.DismissLastActionBanner();
    }

    private void RevealLastOutputButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.RevealLastOutputInExplorer();
    }

    private async void RateAppButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.LicenseService.RequestStoreReviewAsync(_hwnd);
        ViewModel.MarkReviewPromptHandled();
    }

    private async void PdfMergeButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await RequireProAsync(ProFeatureKind.PdfMergeShrink)) return;
        await ViewModel.MergeOrShrinkPdfAsync(shrink: false);
    }

    private async void PdfShrinkButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await RequireProAsync(ProFeatureKind.PdfMergeShrink)) return;
        await ViewModel.MergeOrShrinkPdfAsync(shrink: true);
    }

    private async void ImageConvertButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await RequireProAsync(ProFeatureKind.ImageConvertExifStrip)) return;

        ComboBox formatBox = new()
        {
            Header = "Target Format",
            ItemsSource = Enum.GetValues<ImageTargetFormat>(),
            SelectedItem = ViewModel.Settings.DefaultImageFormat,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        Slider qualitySlider = new()
        {
            Header = "Compression Quality",
            Minimum = 30,
            Maximum = 100,
            Value = ViewModel.Settings.DefaultImageQuality
        };

        CheckBox exifCheck = new()
        {
            Content = "Strip EXIF, GPS location & camera metadata",
            IsChecked = ViewModel.Settings.StripExifByDefault
        };

        NumberBox maxDimBox = new()
        {
            Header = "Max Width/Height (px, 0 = original)",
            Minimum = 0,
            Maximum = 8000,
            Value = 0,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline
        };

        StackPanel panel = new() { Spacing = 10 };
        panel.Children.Add(formatBox);
        panel.Children.Add(qualitySlider);
        panel.Children.Add(exifCheck);
        panel.Children.Add(maxDimBox);

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Batch Image Convert & EXIF Strip",
            Content = panel,
            PrimaryButtonText = "Convert All Images",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ImageTargetFormat format = formatBox.SelectedItem is ImageTargetFormat f ? f : ImageTargetFormat.Jpg;
            int quality = (int)qualitySlider.Value;
            bool strip = exifCheck.IsChecked ?? true;
            int? maxDim = maxDimBox.Value > 0 ? (int)maxDimBox.Value : null;

            ViewModel.Settings.DefaultImageFormat = format;
            ViewModel.Settings.DefaultImageQuality = quality;
            ViewModel.Settings.StripExifByDefault = strip;
            ViewModel.SaveState();

            await ViewModel.ConvertImagesAsync(format, quality, strip, maxDim);
        }
    }

    private async void QrDropButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await RequireProAsync(ProFeatureKind.WifiQrPhoneDrop)) return;
        await ViewModel.StartQrDropAsync();
    }

    private async void StopQrDropButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.StopQrDropAsync();
    }

    private void CopyQrUrlButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ViewModel.QrShareUrl)) return;
        DataPackage pkg = new();
        pkg.SetText(ViewModel.QrShareUrl);
        Clipboard.SetContent(pkg);
        ViewModel.StatusMessage = "Copied Wi-Fi Drop URL to clipboard.";
    }

    private async void SmartZipButton_Click(object sender, RoutedEventArgs e)
    {
        if (!await RequireProAsync(ProFeatureKind.SmartZipPersistentShelves)) return;

        PasswordBox pwdBox = new()
        {
            Header = "Optional AES-256 Password (leave blank for standard ZIP)",
            PlaceholderText = "Optional archive password"
        };

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "Create Smart ZIP Bundle",
            Content = pwdBox,
            PrimaryButtonText = "Create ZIP",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            string? pwd = string.IsNullOrEmpty(pwdBox.Password) ? null : pwdBox.Password;
            await ViewModel.CreateSmartZipAsync(pwd);
        }
    }

    private void ClearShelfButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearActiveShelfItems();
    }

    private void OpenOutputsButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.RevealOutputFolder();
    }

    private async void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        await ShowSettingsDialogAsync();
    }

    private async Task ShowSettingsDialogAsync()
    {
        ToggleSwitch shakeSwitch = new()
        {
            Header = "Shake cursor while dragging to pop shelf",
            IsOn = ViewModel.Settings.ShakeToPopEnabled
        };

        ComboBox sensitivityBox = new()
        {
            Header = "Shake Sensitivity",
            ItemsSource = Enum.GetValues<ShakeSensitivity>(),
            SelectedItem = ViewModel.Settings.ShakeSensitivity,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        ToggleSwitch hotkeySwitch = new()
        {
            Header = "Global Hotkey (Alt + Shift + D)",
            IsOn = ViewModel.Settings.GlobalHotkeyEnabled
        };

        ToggleSwitch screenshotSwitch = new()
        {
            Header = "Auto-Catch Windows Screenshots (Pro)",
            IsOn = ViewModel.Settings.AutoCatchScreenshotsEnabled
        };

#if DEBUG
        ToggleSwitch devProSwitch = new()
        {
            Header = "Developer Pro Preview (DEBUG builds only)",
            IsOn = ViewModel.Settings.DeveloperProPreviewUnlocked
        };
#endif

        TextBlock manifesto = new()
        {
            Text = "Native Windows utilities crafted by Preetam Shenoy — zero subscriptions, zero cloud tracking, instant local speed.",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Opacity = 0.8
        };

        HyperlinkButton brandLink = new()
        {
            Content = "Built by Preetam Shenoy — Updates & App #2 Waitlist",
            NavigateUri = new Uri("https://github.com/preethamshenoy-ai/SnapShell")
        };

        StackPanel panel = new() { Spacing = 10 };
        panel.Children.Add(shakeSwitch);
        panel.Children.Add(sensitivityBox);
        panel.Children.Add(hotkeySwitch);
        panel.Children.Add(screenshotSwitch);
#if DEBUG
        panel.Children.Add(devProSwitch);
#endif
        panel.Children.Add(new MenuFlyoutSeparator());
        panel.Children.Add(manifesto);
        panel.Children.Add(brandLink);

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "SnapShelf Settings & About",
            Content = new ScrollViewer { Content = panel, MaxHeight = 420 },
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.Settings.ShakeToPopEnabled = shakeSwitch.IsOn;
            ViewModel.Settings.ShakeSensitivity = sensitivityBox.SelectedItem is ShakeSensitivity s ? s : ShakeSensitivity.Balanced;
            ViewModel.Settings.GlobalHotkeyEnabled = hotkeySwitch.IsOn;
            ViewModel.Settings.AutoCatchScreenshotsEnabled = screenshotSwitch.IsOn;

            _shakeHook.Enabled = ViewModel.Settings.ShakeToPopEnabled;
            _shakeHook.Sensitivity = ViewModel.Settings.ShakeSensitivity;
            _msgHooks.SetHotkeyEnabled(ViewModel.Settings.GlobalHotkeyEnabled);

            if (ViewModel.Settings.AutoCatchScreenshotsEnabled)
            {
                _screenshotWatcher.StartFolderWatcher();
            }

#if DEBUG
            ViewModel.LicenseService.SetDeveloperPreviewUnlocked(devProSwitch.IsOn);
#endif
            ViewModel.SaveState();
            ViewModel.StatusMessage = "Settings saved.";
        }
    }

    private void ExitApplication()
    {
        _isClosingForExit = true;
        Close();
    }

    private async void ShelfWindow_Closed(object sender, WindowEventArgs args)
    {
        _shakeHook.Dispose();
        _msgHooks.Dispose();
        _screenshotWatcher.Dispose();
        await ViewModel.StopQrDropAsync();
        ViewModel.SaveState();
    }
}
