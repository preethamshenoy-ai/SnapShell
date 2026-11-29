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
    private const int DefaultWindowWidth = 500;
    private const int DefaultWindowHeight = 660;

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
        // The title bar has its own Pin, Settings and Hide buttons, so collapse the system caption
        // buttons; otherwise the system Close button sits on top of the Hide button.
        _appWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Collapsed;

        // The defaults are effective pixels, but AppWindow sizes are physical pixels, so scale them
        // for the display. Otherwise the shelf is cramped and clipped at 125-200% display scaling.
        var (width, height) = WindowMessageHooks.ScaleToPhysicalPixels(_hwnd, DefaultWindowWidth, DefaultWindowHeight);
        _appWindow.Resize(new SizeInt32(width, height));

        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = ViewModel.IsPinned;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsResizable = true;
        }

        var (x, y) = WindowMessageHooks.GetClampedPositionNearCursor(_hwnd, width, height);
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
        if (!DispatcherQueue.HasThreadAccess)
        {
            DispatcherQueue.TryEnqueue(() => ViewModel_PropertyChanged(sender, e));
            return;
        }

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
        ActionsPanel.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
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
            ProBadgeText.Text = "GET PRO";
            ProBadgeButton.ClearValue(Control.BackgroundProperty);
            ProBadgeButton.ClearValue(Control.ForegroundProperty);
        }
    }

    private void UpdatePinVisual()
    {
        PinIcon.Glyph = ViewModel.IsPinned ? "\uE840" : "\uE718";
        PinButton.SetValue(ToolTipService.ToolTipProperty,
            ViewModel.IsPinned ? "Shelf stays above other windows" : "Keep shelf above other windows");
        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = ViewModel.IsPinned;
        }
    }

    private void OnMouseShakeDetected(POINT cursorPoint)
    {
        DispatcherQueue.TryEnqueue(() => ShowShelfNearCursor(cursorPoint));
    }

    private void ShowShelfNearCursor(POINT? pt)
    {
        int w = _appWindow.Size.Width > 0 ? _appWindow.Size.Width : DefaultWindowWidth;
        int h = _appWindow.Size.Height > 0 ? _appWindow.Size.Height : DefaultWindowHeight;
        var (x, y) = WindowMessageHooks.GetClampedPositionNearCursor(_hwnd, w, h, pt);
        _appWindow.Move(new PointInt32(x, y));
        ShowShelfAtCurrentPosition();
    }

    private void ShowShelfAtCurrentPosition()
    {
        _appWindow.Show();
        Activate();
    }

    /// <summary>Shows the shelf when SnapShelf is launched again while already running.</summary>
    public void ShowForRelaunch() => ShowShelfNearCursor(null);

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

    private void RootGrid_DragEnter(object sender, DragEventArgs e)
    {
        if (CanAcceptDrop(e.DataView))
        {
            DropSurface.BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(255, 0, 120, 212));
            DropSurface.BorderThickness = new Thickness(2);
        }
    }

    private void RootGrid_DragLeave(object sender, DragEventArgs e) => ResetDropSurface();

    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (CanAcceptDrop(e.DataView))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = $"Stage on {ViewModel.ActiveShelf.Name}";
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        ResetDropSurface();
        try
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
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Could not add the dropped item: {ex.Message}";
        }
    }

    private static bool CanAcceptDrop(DataPackageView dataView) =>
        dataView.Contains(StandardDataFormats.StorageItems) ||
        dataView.Contains(StandardDataFormats.WebLink) ||
        dataView.Contains(StandardDataFormats.Text);

    private void ResetDropSurface()
    {
        DropSurface.ClearValue(Border.BorderBrushProperty);
        DropSurface.BorderThickness = new Thickness(1);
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
            : ("Make SnapShelf your offline toolkit", "One small purchase unlocks every local action, forever.");

        StackPanel body = new() { Spacing = 7 };
        body.Children.Add(new TextBlock
        {
            Text = desc,
            TextWrapping = TextWrapping.Wrap
        });

        body.Children.Add(new Border
        {
            Background = new SolidColorBrush(ColorHelper.FromArgb(24, 0, 120, 212)),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7),
            Margin = new Thickness(0, 3, 0, 1),
            Child = new TextBlock
            {
                Text = $"{price} once  •  No subscription  •  Files stay on your PC",
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            }
        });

        string[] bullets =
        [
            "Merge and compress PDFs",
            "Convert images and remove EXIF/GPS data",
            "Send files to a phone over local Wi-Fi",
            "Auto-catch Windows screenshots",
            "Create encrypted ZIPs and project shelves"
        ];
        foreach (string line in bullets)
        {
            Grid featureRow = new() { ColumnSpacing = 8 };
            featureRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            featureRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            featureRow.Children.Add(new FontIcon
            {
                Glyph = "\uE73E",
                FontSize = 11,
                Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 16, 124, 16)),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 3, 0, 0)
            });
            TextBlock featureText = new()
            {
                Text = line,
                FontSize = 12,
                Opacity = 0.88,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(featureText, 1);
            featureRow.Children.Add(featureText);
            body.Children.Add(featureRow);
        }

        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = title,
            Content = body,
            PrimaryButtonText = $"Buy {price}",
            SecondaryButtonText = "Restore",
            CloseButtonText = "Not now",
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

    private async void DeleteShelfButton_Click(object sender, RoutedEventArgs e)
    {
        bool isOnlyShelf = ViewModel.ShelfTabs.Count <= 1;
        string title = isOnlyShelf ? "Clear Quick Shelf?" : $"Remove {ViewModel.ActiveShelf.Name}?";
        string message = isOnlyShelf
            ? "This removes every item from the shelf. Your original files stay where they are."
            : $"This removes the shelf and its {ViewModel.ActiveShelf.Items.Count} item(s). Your original files stay where they are.";
        if (!await ConfirmAsync(title, message, isOnlyShelf ? "Clear shelf" : "Remove shelf")) return;
        ViewModel.DeleteActiveShelf();
    }

    private async void AddFilesButton_Click(object sender, RoutedEventArgs e)
    {
        try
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
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Could not open the file picker: {ex.Message}";
        }
    }

    private async void PasteClipboardButton_Click(object sender, RoutedEventArgs e)
    {
        try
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
            else
            {
                ViewModel.StatusMessage = "The clipboard does not contain a file, image, link, or text.";
            }
        }
        catch (Exception ex)
        {
            ViewModel.StatusMessage = $"Could not read the clipboard: {ex.Message}";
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

    private async void ClearShelfButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.Items.Count == 0) return;
        if (!await ConfirmAsync(
                "Clear this shelf?",
                $"Remove all {ViewModel.Items.Count} item(s) from {ViewModel.ActiveShelf.Name}? Your original files stay where they are.",
                "Clear shelf")) return;
        ViewModel.ClearActiveShelfItems();
    }

    private async Task<bool> ConfirmAsync(string title, string message, string primaryButtonText)
    {
        ContentDialog dialog = new()
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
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
            Content = "Built by Preetam Shenoy — updates and support on GitHub",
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
            else
            {
                _screenshotWatcher.StopFolderWatcher();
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
