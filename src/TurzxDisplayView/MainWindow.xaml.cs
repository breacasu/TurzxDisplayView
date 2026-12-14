using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using TurzxDisplayView.Core;

namespace TurzxDisplayView;

public partial class MainWindow : Window
{
    private readonly FramePipeClient _client = new();
    private readonly Dictionary<int, FrameMessage> _frames = new();
    private readonly Dictionary<int, BitmapImage> _images = new();
    private readonly Dictionary<int, FrameMessage> _pendingFrames = new();
    private readonly object _pendingLock = new();
    private readonly ObservableCollection<DisplayOption> _displayOptions = new();
    private int _uiUpdateScheduled;
    private bool _isConnected;

    public MainWindow()
    {
        InitializeComponent();
        DisplaySelector.ItemsSource = _displayOptions;
        _client.StatusChanged += OnStatusChanged;
        _client.FrameReceived += OnFrameReceived;
        _client.ConnectionChanged += OnConnectionChanged;
        _client.Start();
    }

    private void OnStatusChanged(string status)
    {
        Dispatcher.BeginInvoke(new Action(() => StatusText.Text = status));
    }

    private void OnConnectionChanged(bool connected)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _isConnected = connected;
            ShowSelectedFrame();
        }));
    }

    private void OnFrameReceived(FrameMessage frame)
    {
        lock (_pendingLock)
            _pendingFrames[frame.MonitorIndex] = frame;

        if (Interlocked.CompareExchange(ref _uiUpdateScheduled, 1, 0) == 0)
            Dispatcher.BeginInvoke(new Action(ApplyPendingFrames));
    }

    private void ApplyPendingFrames()
    {
        while (true)
        {
            Dictionary<int, FrameMessage> updates;
            lock (_pendingLock)
            {
                if (_pendingFrames.Count == 0)
                    break;
                updates = new Dictionary<int, FrameMessage>(_pendingFrames);
                _pendingFrames.Clear();
            }

            foreach (FrameMessage frame in updates.Values)
            {
                try
                {
                    _frames[frame.MonitorIndex] = frame;
                    _images[frame.MonitorIndex] = DecodeImage(frame.ImageData);
                    EnsureDisplayOption(frame);
                }
                catch (Exception ex)
                {
                    StatusText.Text = "Could not decode frame: " + ex.Message;
                }
            }
        }

        Interlocked.Exchange(ref _uiUpdateScheduled, 0);
        if (HasPendingFrames() && Interlocked.CompareExchange(ref _uiUpdateScheduled, 1, 0) == 0)
            Dispatcher.BeginInvoke(new Action(ApplyPendingFrames));

        ShowSelectedFrame();
    }

    private bool HasPendingFrames()
    {
        lock (_pendingLock)
            return _pendingFrames.Count > 0;
    }

    private void EnsureDisplayOption(FrameMessage frame)
    {
        DisplayOption? option = _displayOptions.FirstOrDefault(item => item.MonitorIndex == frame.MonitorIndex);
        if (option == null)
        {
            option = new DisplayOption(frame.MonitorIndex, frame.DisplayName);
            _displayOptions.Add(option);
            if (DisplaySelector.SelectedItem == null)
                DisplaySelector.SelectedItem = option;
        }
        else if (!string.Equals(option.DisplayName, frame.DisplayName, StringComparison.Ordinal))
        {
            option.DisplayName = frame.DisplayName;
            DisplaySelector.Items.Refresh();
        }
    }

    private void DisplaySelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ShowSelectedFrame();
    }

    private void ShowSelectedFrame()
    {
        if (DisplaySelector.SelectedItem is not DisplayOption option || !_images.TryGetValue(option.MonitorIndex, out BitmapImage? image))
        {
            PreviewImage.Source = null;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            DisconnectedOverlay.Visibility = Visibility.Collapsed;
            SaveJpegButton.IsEnabled = false;
            SavePngButton.IsEnabled = false;
            return;
        }

        PreviewImage.Source = image;
        PreviewPlaceholder.Visibility = Visibility.Collapsed;
        SaveJpegButton.IsEnabled = true;
        SavePngButton.IsEnabled = true;
        FrameMessage frame = _frames[option.MonitorIndex];
        string timestamp = new DateTime(frame.TimestampUtcTicks, DateTimeKind.Utc).ToString("HH:mm:ss.fff");
        if (_isConnected)
        {
            FrameInfoText.Text = $"{frame.Width}x{frame.Height} | {frame.ImageData.Length / 1024.0:F1} KB | {timestamp} UTC";
            DisconnectedOverlay.Visibility = Visibility.Collapsed;
        }
        else
        {
            FrameInfoText.Text = $"Last frame {timestamp} UTC";
            DisconnectedOverlay.Visibility = Visibility.Visible;
        }
    }

    private void SaveJpeg_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedFrame(out FrameMessage? frame) || frame == null)
            return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JPEG image (*.jpg)|*.jpg|All files (*.*)|*.*",
            DefaultExt = ".jpg",
            FileName = "turzx-display.jpg"
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            File.WriteAllBytes(dialog.FileName, frame.ImageData);
            StatusText.Text = "Saved: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Save failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SavePng_Click(object sender, RoutedEventArgs e)
    {
        if (!TryGetSelectedFrame(out FrameMessage? frame) || frame == null)
            return;

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "PNG image (*.png)|*.png|All files (*.*)|*.*",
            DefaultExt = ".png",
            FileName = "turzx-display.png"
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            using var input = new MemoryStream(frame.ImageData);
            using var bitmap = new Bitmap(input);
            bitmap.Save(dialog.FileName, ImageFormat.Png);
            StatusText.Text = "Saved: " + dialog.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Save failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private bool TryGetSelectedFrame(out FrameMessage? frame)
    {
        frame = null;
        if (DisplaySelector.SelectedItem is not DisplayOption option)
            return false;
        return _frames.TryGetValue(option.MonitorIndex, out frame);
    }

    private static BitmapImage DecodeImage(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _client.Dispose();
    }

    private sealed class DisplayOption
    {
        public DisplayOption(int monitorIndex, string displayName)
        {
            MonitorIndex = monitorIndex;
            DisplayName = displayName;
        }

        public int MonitorIndex { get; }

        public string DisplayName { get; set; }

        public override string ToString() => DisplayName;
    }
}
