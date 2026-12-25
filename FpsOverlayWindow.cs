using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FufuConsole
{
    /// <summary>
    /// 游戏内左上角的 FPS 悬浮小卡片：奶油圆角底 + 播放贴纸 + 粉色大数字 + CPU/GPU。
    /// 可整张拖动、右下角小把手拖动缩放（LayoutTransform，等比缩放），位置和大小存 ui-settings.ini。
    /// </summary>
    public class FpsOverlayWindow : Window
    {
        private const double MinScale = 0.6;
        private const double MaxScale = 2.4;
        private const string DefaultScaleText = "0.9";

        private readonly FpsOverlayService _service;
        private readonly DispatcherTimer _timer;
        private TextBlock _fpsText;
        private TextBlock _cpuText;
        private TextBlock _gpuText;
        private Border _card;
        private Border _grip;
        private ScaleTransform _scaleTransform;
        private double _scale = 0.9;
        private bool _resizing;
        private Point _resizeStart;
        private double _resizeStartScale;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        private void LogRect(string tag)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                RECT r;
                GetWindowRect(hwnd, out r);
                _service.Log(tag + ": WindowLeft/Top=" + Left.ToString("0.##", CultureInfo.InvariantCulture) + "," + Top.ToString("0.##", CultureInfo.InvariantCulture) +
                             " size=" + ActualWidth.ToString("0.#", CultureInfo.InvariantCulture) + "x" + ActualHeight.ToString("0.#", CultureInfo.InvariantCulture) +
                             " winRect=" + r.Left + "," + r.Top + " " + (r.Right - r.Left) + "x" + (r.Bottom - r.Top) +
                             " dpi=" + VisualTreeHelper.GetDpi(this).DpiScaleX.ToString("0.##", CultureInfo.InvariantCulture));
            }
            catch { }
        }

        public FpsOverlayWindow(FpsOverlayService service)
        {
            _service = service;
            Title = "LinneaFpsOverlay";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;

            double left = 16;
            double top = 16;
            double scale = 0.9;
            double.TryParse(Core.GetUi("FpsOverlayLeft", "16"), NumberStyles.Float, CultureInfo.InvariantCulture, out left);
            double.TryParse(Core.GetUi("FpsOverlayTop", "16"), NumberStyles.Float, CultureInfo.InvariantCulture, out top);
            double.TryParse(Core.GetUi("FpsOverlayScale", DefaultScaleText), NumberStyles.Float, CultureInfo.InvariantCulture, out scale);
            if (left < 0 || left > 4000) left = 16;
            if (top < 0 || top > 3000) top = 16;
            if (scale < MinScale || scale > MaxScale) scale = 0.9;
            _scale = scale;
            Left = left;
            Top = top;

            FontFamily = new FontFamily("Microsoft YaHei UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            BuildUi();

            SourceInitialized += delegate
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                ex |= WS_EX_TOOLWINDOW | WS_EX_LAYERED;
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            };

            Loaded += delegate
            {
                LogRect("Loaded");
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
                ScaleTransform st = _card.RenderTransform as ScaleTransform;
                if (st != null)
                {
                    DoubleAnimation sx = new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(220));
                    sx.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                    st.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                    DoubleAnimation sy = new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(220));
                    sy.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                    st.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
                }
            };

            LocationChanged += delegate { LogRect("LocationChanged"); };
            SizeChanged += delegate { LogRect("SizeChanged"); };

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(1000);
            _timer.Tick += delegate { UpdateValues(); };
            _timer.Start();
            UpdateValues();

            Closed += delegate { _timer.Stop(); };
        }

        private void BuildUi()
        {
            _card = new Border();
            _card.CornerRadius = new CornerRadius(12);
            _card.Background = new SolidColorBrush(Color.FromArgb(0xF2, 0xFF, 0xF9, 0xF4));
            _card.BorderBrush = new SolidColorBrush(Color.FromRgb(0xF4, 0xB6, 0xB4));
            _card.BorderThickness = new Thickness(1);
            _card.Padding = new Thickness(8, 4, 11, 4);
            _card.Margin = new Thickness(0, 0, 10, 10);
            _card.Cursor = Cursors.SizeAll;
            _card.ToolTip = "拖动移动；右下角小方块可调整大小";
            _card.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 10,
                ShadowDepth = 2,
                Direction = 270,
                Opacity = 0.26,
                Color = Color.FromRgb(0x8A, 0x5A, 0x5A)
            };
            _card.RenderTransformOrigin = new Point(0.5, 0.5);
            _card.RenderTransform = new ScaleTransform(1, 1);
            _scaleTransform = new ScaleTransform(_scale, _scale);
            _card.LayoutTransform = _scaleTransform;
            _card.MouseLeftButtonDown += OnCardMouseDown;

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Image icon = new Image();
            icon.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/icons/play.png"));
            icon.Width = 20;
            icon.Height = 20;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.Margin = new Thickness(0, 0, 5, 0);
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            row.Children.Add(icon);

            StackPanel fpsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _fpsText = new TextBlock();
            _fpsText.Text = "—";
            _fpsText.FontSize = 17;
            _fpsText.FontWeight = FontWeights.Bold;
            _fpsText.Foreground = new SolidColorBrush(Color.FromRgb(0xE4, 0x65, 0x71));
            _fpsText.VerticalAlignment = VerticalAlignment.Center;
            _fpsText.MinWidth = 34;
            _fpsText.TextAlignment = TextAlignment.Right;
            fpsPanel.Children.Add(_fpsText);

            TextBlock fpsLabel = new TextBlock();
            fpsLabel.Text = "FPS";
            fpsLabel.FontSize = 8.5;
            fpsLabel.FontWeight = FontWeights.SemiBold;
            fpsLabel.Foreground = new SolidColorBrush(Color.FromRgb(0xA0, 0x83, 0x88));
            fpsLabel.Margin = new Thickness(3, 0, 0, 2);
            fpsLabel.VerticalAlignment = VerticalAlignment.Bottom;
            fpsPanel.Children.Add(fpsLabel);
            row.Children.Add(fpsPanel);

            Border sep = new Border();
            sep.Width = 1;
            sep.Height = 18;
            sep.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xDD, 0xD8));
            sep.Margin = new Thickness(8, 0, 8, 0);
            sep.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(sep);

            StackPanel stats = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _cpuText = new TextBlock();
            _cpuText.Text = "CPU —";
            _cpuText.FontSize = 9.5;
            _cpuText.FontWeight = FontWeights.SemiBold;
            _cpuText.Foreground = new SolidColorBrush(Color.FromRgb(0x7A, 0x5A, 0x5F));
            stats.Children.Add(_cpuText);
            _gpuText = new TextBlock();
            _gpuText.Text = "GPU —";
            _gpuText.FontSize = 9.5;
            _gpuText.FontWeight = FontWeights.SemiBold;
            _gpuText.Foreground = new SolidColorBrush(Color.FromRgb(0x7A, 0x5A, 0x5F));
            _gpuText.Margin = new Thickness(0, 1, 0, 0);
            stats.Children.Add(_gpuText);
            row.Children.Add(stats);

            _card.Child = row;

            // 右下角缩放手柄
            Grid rootGrid = new Grid();
            rootGrid.Children.Add(_card);
            _grip = new Border();
            _grip.Width = 16;
            _grip.Height = 16;
            _grip.CornerRadius = new CornerRadius(5);
            _grip.Background = new SolidColorBrush(Color.FromArgb(0xE6, 0xF2, 0x7C, 0x86));
            _grip.HorizontalAlignment = HorizontalAlignment.Right;
            _grip.VerticalAlignment = VerticalAlignment.Bottom;
            _grip.Margin = new Thickness(0, 0, 0, 0);
            _grip.Cursor = Cursors.SizeNWSE;
            _grip.ToolTip = "拖动调整大小";
            Canvas gripCanvas = new Canvas { Width = 16, Height = 16 };
            Line l1 = new Line();
            l1.X1 = 11; l1.Y1 = 5; l1.X2 = 5; l1.Y2 = 11;
            l1.Stroke = Brushes.White; l1.StrokeThickness = 1.4;
            l1.StrokeStartLineCap = PenLineCap.Round; l1.StrokeEndLineCap = PenLineCap.Round;
            gripCanvas.Children.Add(l1);
            Line l2 = new Line();
            l2.X1 = 11; l2.Y1 = 9; l2.X2 = 9; l2.Y2 = 11;
            l2.Stroke = Brushes.White; l2.StrokeThickness = 1.4;
            l2.StrokeStartLineCap = PenLineCap.Round; l2.StrokeEndLineCap = PenLineCap.Round;
            gripCanvas.Children.Add(l2);
            _grip.Child = gripCanvas;
            _grip.MouseLeftButtonDown += OnGripMouseDown;
            _grip.MouseMove += OnGripMouseMove;
            _grip.MouseLeftButtonUp += OnGripMouseUp;
            _grip.LostMouseCapture += delegate { _resizing = false; };
            rootGrid.Children.Add(_grip);

            Content = rootGrid;
        }

        private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            LogRect("CardMouseDown(before)");
            try { DragMove(); } catch (Exception ex) { _service.Log("DragMove exception: " + ex.Message); }
            LogRect("CardMouseDown(afterDrag)");
            if (Left < 0) Left = 0;
            if (Top < 0) Top = 0;
            SavePlacement();
        }

        private void OnGripMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _resizing = true;
            _resizeStart = e.GetPosition(this);
            _resizeStartScale = _scale;
            LogRect("GripMouseDown");
            _grip.CaptureMouse();
            e.Handled = true;
        }

        private void OnGripMouseMove(object sender, MouseEventArgs e)
        {
            if (!_resizing || e.LeftButton != MouseButtonState.Pressed) return;
            Point p = e.GetPosition(this);
            double delta = ((p.X - _resizeStart.X) + (p.Y - _resizeStart.Y)) / 2.0;
            double ns = _resizeStartScale + delta / 200.0;
            if (ns < MinScale) ns = MinScale;
            if (ns > MaxScale) ns = MaxScale;
            ApplyScale(ns);
        }

        private void OnGripMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_resizing) return;
            _resizing = false;
            _grip.ReleaseMouseCapture();
            LogRect("GripMouseUp");
            SavePlacement();
            e.Handled = true;
        }

        private void ApplyScale(double s)
        {
            _scale = s;
            if (_scaleTransform != null)
            {
                _scaleTransform.ScaleX = s;
                _scaleTransform.ScaleY = s;
            }
        }

        private void SavePlacement()
        {
            Core.SetUi("FpsOverlayLeft", Left.ToString("0.##", CultureInfo.InvariantCulture));
            Core.SetUi("FpsOverlayTop", Top.ToString("0.##", CultureInfo.InvariantCulture));
            Core.SetUi("FpsOverlayScale", _scale.ToString("0.###", CultureInfo.InvariantCulture));
        }

        private void ReassertTopmost()
        {
            // 游戏启动/切换全屏时，置顶层级可能被游戏窗口压下去；每秒拉回一次（不抢焦点、不改位置大小）
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero) SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
            catch { }
        }

        private void UpdateValues()
        {
            ReassertTopmost();
            int fps = _service.TakeFps();
            _fpsText.Text = fps.ToString(CultureInfo.InvariantCulture);
            float cpu = _service.CurrentCpu;
            float gpu = _service.CurrentGpu;
            _cpuText.Text = "CPU " + Math.Round(cpu).ToString(CultureInfo.InvariantCulture) + "%";
            _gpuText.Text = gpu < 0 ? "GPU N/A" : "GPU " + Math.Round(gpu).ToString(CultureInfo.InvariantCulture) + "%";
        }
    }
}
