using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace FufuConsole
{
    /// <summary>和主界面同风格的弹窗（替代系统 MessageBox）：奶油圆角卡片 + 贴纸图标 + 粉色按钮。</summary>
    public class CuteDialog : Window
    {
        private bool _confirmed;

        private CuteDialog(Window owner, string iconName, string title, string message, string okText, string cancelText)
        {
            Owner = owner;
            Title = "莉奈娅启动器";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.Height;
            Width = 450;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            Border root = new Border();
            root.Margin = new Thickness(18);
            root.CornerRadius = new CornerRadius(22);
            root.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF9, 0xF4));
            root.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xE7, 0xE0));
            root.BorderThickness = new Thickness(1);
            root.Padding = new Thickness(22, 20, 22, 16);
            root.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 28,
                ShadowDepth = 5,
                Direction = 270,
                Opacity = 0.30,
                Color = Color.FromRgb(0x8A, 0x5A, 0x5A)
            };
            root.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
            root.RenderTransformOrigin = new Point(0.5, 0.5);
            ScaleTransform scale = new ScaleTransform(0.94, 0.94);
            root.RenderTransform = scale;
            root.Opacity = 0;

            StackPanel content = new StackPanel();

            Grid head = new Grid();
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Image icon = new Image();
            icon.Source = new BitmapImage(new Uri("pack://application:,,,/Assets/icons/" + iconName + ".png"));
            icon.Width = 58;
            icon.Height = 58;
            icon.Stretch = Stretch.Uniform;
            icon.VerticalAlignment = VerticalAlignment.Top;
            icon.Margin = new Thickness(0, 0, 12, 0);
            RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
            head.Children.Add(icon);

            TextBlock titleBlock = new TextBlock();
            titleBlock.Text = title;
            titleBlock.FontSize = 18;
            titleBlock.FontWeight = FontWeights.Bold;
            titleBlock.Foreground = new SolidColorBrush(Color.FromRgb(0x4B, 0x34, 0x39));
            titleBlock.TextWrapping = TextWrapping.Wrap;
            titleBlock.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(titleBlock, 1);
            head.Children.Add(titleBlock);
            content.Children.Add(head);

            TextBlock msgBlock = new TextBlock();
            msgBlock.Text = message;
            msgBlock.FontSize = 12.5;
            msgBlock.Foreground = new SolidColorBrush(Color.FromRgb(0x86, 0x6A, 0x6E));
            msgBlock.TextWrapping = TextWrapping.Wrap;
            msgBlock.LineHeight = 22;
            msgBlock.Margin = new Thickness(2, 12, 2, 0);
            content.Children.Add(msgBlock);

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };

            Button focusButton = null;

            if (!string.IsNullOrEmpty(cancelText))
            {
                Button cancel = new Button();
                cancel.Style = (Style)Application.Current.FindResource("GhostButton");
                cancel.Content = cancelText;
                cancel.Padding = new Thickness(18, 9, 18, 9);
                cancel.FontSize = 13;
                cancel.MinWidth = 92;
                cancel.IsCancel = true;
                cancel.IsDefault = true;
                cancel.Click += delegate { _confirmed = false; Close(); };
                buttons.Children.Add(cancel);
                focusButton = cancel;

                Button ok = new Button();
                ok.Style = (Style)Application.Current.FindResource("PrimaryButton");
                ok.Content = okText;
                ok.Padding = new Thickness(18, 9, 18, 9);
                ok.FontSize = 13;
                ok.MinWidth = 104;
                ok.Margin = new Thickness(8, 0, 0, 0);
                ok.Click += delegate { _confirmed = true; Close(); };
                buttons.Children.Add(ok);
            }
            else
            {
                Button ok = new Button();
                ok.Style = (Style)Application.Current.FindResource("PrimaryButton");
                ok.Content = okText;
                ok.Padding = new Thickness(20, 9, 20, 9);
                ok.FontSize = 13;
                ok.MinWidth = 96;
                ok.IsDefault = true;
                ok.IsCancel = true;
                ok.Click += delegate { _confirmed = true; Close(); };
                buttons.Children.Add(ok);
                focusButton = ok;
            }
            content.Children.Add(buttons);

            root.Child = content;
            Content = root;

            Loaded += delegate
            {
                DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
                fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                root.BeginAnimation(OpacityProperty, fade);

                DoubleAnimation sx = new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(200));
                sx.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
                DoubleAnimation sy = new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(200));
                sy.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);

                if (focusButton != null) focusButton.Focus();
            };
        }

        public static bool Confirm(Window owner, string iconName, string title, string message, string okText, string cancelText)
        {
            CuteDialog d = new CuteDialog(owner, iconName, title, message, okText, cancelText);
            d.ShowDialog();
            return d._confirmed;
        }

        public static void Info(Window owner, string iconName, string title, string message, string okText)
        {
            CuteDialog d = new CuteDialog(owner, iconName, title, message, okText, null);
            d.ShowDialog();
        }
    }
}
