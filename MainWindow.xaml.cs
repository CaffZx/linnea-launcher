using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace FufuConsole
{
    internal static class Paths
    {
        public static readonly string BaseDir = AppContext.BaseDirectory;
        public static readonly string ConfigPath = Path.Combine(BaseDir, @"Plugins\FuFuPlugin\config.ini");
        public static readonly string PluginPath = Path.Combine(BaseDir, @"Plugins\FuFuPlugin\FufuLauncher.UnlockerIsland.dll");
        public static readonly string LauncherDllPath = Path.Combine(BaseDir, "Launcher.dll");
        public static readonly string UiConfigPath = Path.Combine(BaseDir, "ui-settings.ini");
    }

    internal static class IniUtil
    {
        public static string GetKey(string[] lines, string section, string key, string fallback)
        {
            bool inSec = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string l = lines[i].Trim();
                if (l.Length > 1 && l[0] == '[' && l[l.Length - 1] == ']')
                {
                    inSec = l.Substring(1, l.Length - 2).Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (inSec)
                {
                    int eq = l.IndexOf('=');
                    if (eq > 0 && l.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        return l.Substring(eq + 1).Trim();
                    }
                }
            }
            return fallback;
        }

        public static void SetKey(List<string> lines, string section, string key, string value)
        {
            int secStart = -1;
            int secEnd = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                string l = lines[i].Trim();
                if (l.Length > 1 && l[0] == '[' && l[l.Length - 1] == ']')
                {
                    if (secStart >= 0) { secEnd = i; break; }
                    if (l.Substring(1, l.Length - 2).Trim().Equals(section, StringComparison.OrdinalIgnoreCase)) secStart = i;
                }
            }
            if (secStart >= 0)
            {
                for (int i = secStart + 1; i < secEnd; i++)
                {
                    string l = lines[i].Trim();
                    int eq = l.IndexOf('=');
                    if (eq > 0 && l.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = key + " = " + value;
                        return;
                    }
                }
                lines.Insert(secStart + 1, key + " = " + value);
                return;
            }
            if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
            lines.Add("[" + section + "]");
            lines.Add(key + " = " + value);
        }
    }

    internal static class Core
    {
        [DllImport("Launcher.dll", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)]
        private static extern int LaunchGameAndInject(string gamePath, string dllPath, string commandLineArgs,
            StringBuilder errorMessage, int errorMessageSize);

        private static readonly string[] GameCandidates = new string[]
        {
            @"D:\Yuanshen\Genshin Impact\Genshin Impact Game\YuanShen.exe",
            @"D:\Program Files\Genshin Impact\Genshin Impact Game\YuanShen.exe",
            @"C:\Program Files\Genshin Impact\Genshin Impact Game\YuanShen.exe",
            @"C:\Program Files\Genshin Impact\Genshin Impact Game\GenshinImpact.exe"
        };

        public static Process FindGame()
        {
            string[] names = new string[] { "YuanShen", "GenshinImpact" };
            for (int i = 0; i < names.Length; i++)
            {
                Process[] ps = Process.GetProcessesByName(names[i]);
                if (ps != null && ps.Length > 0) return ps[0];
            }
            return null;
        }

        public static void KillGame()
        {
            string[] names = new string[] { "YuanShen", "GenshinImpact" };
            for (int i = 0; i < names.Length; i++)
            {
                Process[] ps = Process.GetProcessesByName(names[i]);
                for (int j = 0; j < ps.Length; j++)
                {
                    try { ps[j].Kill(); } catch { }
                }
            }
        }

        public static string DetectGamePath()
        {
            for (int i = 0; i < GameCandidates.Length; i++)
            {
                if (File.Exists(GameCandidates[i])) return GameCandidates[i];
            }
            return "";
        }

        private static string[] ReadUiLines()
        {
            try
            {
                if (File.Exists(Paths.UiConfigPath)) return File.ReadAllLines(Paths.UiConfigPath, Encoding.UTF8);
            }
            catch { }
            return new string[0];
        }

        public static string GetUi(string key, string fallback)
        {
            return IniUtil.GetKey(ReadUiLines(), "UI", key, fallback);
        }

        public static void SaveUi(string gamePath, string launchArgs)
        {
            try
            {
                List<string> lines = new List<string>(ReadUiLines());
                IniUtil.SetKey(lines, "UI", "GamePath", gamePath ?? "");
                IniUtil.SetKey(lines, "UI", "LaunchArgs", launchArgs ?? "");
                File.WriteAllLines(Paths.UiConfigPath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static void SetUi(string key, string value)
        {
            try
            {
                List<string> lines = new List<string>(ReadUiLines());
                IniUtil.SetKey(lines, "UI", key, value ?? "");
                File.WriteAllLines(Paths.UiConfigPath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        public static int Launch(string gamePath, string launchArgs, out string message)
        {
            message = "";
            gamePath = (gamePath ?? "").Trim().Trim('"');
            if (gamePath.Length == 0 || !File.Exists(gamePath))
            {
                message = "找不到游戏程序，请先选择正确的 YuanShen.exe。";
                return -1;
            }
            if (!File.Exists(Paths.LauncherDllPath))
            {
                message = "缺少 Launcher.dll（注入模块），请确认控制台目录文件完整。";
                return -2;
            }
            if (!File.Exists(Paths.PluginPath))
            {
                message = "缺少插件 FufuLauncher.UnlockerIsland.dll，请确认 Plugins 目录完整。";
                return -3;
            }

            string cmd = "\"" + gamePath + "\"";
            string extra = (launchArgs ?? "").Trim();
            if (extra.Length > 0) cmd = cmd + " " + extra;

            StringBuilder err = new StringBuilder(1024);
            int rc;
            try
            {
                rc = LaunchGameAndInject(gamePath, Paths.PluginPath, cmd, err, err.Capacity);
            }
            catch (Exception ex)
            {
                message = "调用注入模块失败：" + ex.Message;
                return -4;
            }

            if (rc != 0)
            {
                string detail = err.ToString();
                message = "启动/注入失败（代码 " + rc + "）" + (detail.Length > 0 ? "：" + detail : "，请查看 Launcher.log。");
                return rc;
            }

            message = "已注入插件并启动游戏。";
            return 0;
        }

        public static int RunLaunchCli()
        {
            string gp = GetUi("GamePath", "");
            if (gp.Length == 0 || !File.Exists(gp)) gp = DetectGamePath();
            string la = GetUi("LaunchArgs", "-screen-fullscreen 1");
            string msg;
            int rc;
            if (FindGame() != null)
            {
                rc = -9;
                msg = "游戏已在运行，未重复启动。";
            }
            else
            {
                rc = Launch(gp, la, out msg);
            }
            try
            {
                File.WriteAllText(Path.Combine(Paths.BaseDir, "ui-launch.log"),
                    string.Format("{0} rc={1} {2}\r\n", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), rc, msg),
                    new UTF8Encoding(false));
            }
            catch { }
            return rc == 0 ? 0 : 1;
        }
    }

    public partial class MainWindow : Window
    {
        private List<string> _cfgLines = new List<string>();
        private string _pageTag = "start";
        private string _gamePath = "";
        private string _launchArgs = "-screen-fullscreen 1";
        private TextBox _txtGamePath;
        private TextBox _txtArgs;
        private List<RadioButton> _presetChips = new List<RadioButton>();
        private bool _presetSync;
        private Button _keyCaptureButton;
        private string _keyCaptureKey;
        private object _keyCaptureOld;
        private SolidColorBrush _ghostFg;
        private DispatcherTimer _saveTimer;
        private DispatcherTimer _gameTimer;
        private bool _launching;
        private Button _bigLaunchButton;
        private ScaleTransform _bigPulse;
        private ScaleTransform _bigBounce;
        private DispatcherTimer _cooldownTimer;
        private bool _fpsOverlayEnabled = true;
        private ToggleButton _fpsOverlayToggle;

        public MainWindow()
        {
            InitializeComponent();
            _ghostFg = new SolidColorBrush(Color.FromRgb(0xB8, 0x5C, 0x66));

            LoadCfg();
            _gamePath = Core.DetectGamePath();
            string savedPath = Core.GetUi("GamePath", "");
            if (savedPath.Length > 0 && File.Exists(savedPath)) _gamePath = savedPath;
            _launchArgs = Core.GetUi("LaunchArgs", "-screen-fullscreen 1");
            _fpsOverlayEnabled = Core.GetUi("FpsOverlay", "1") != "0";
            if (SidebarFpsToggle != null) SidebarFpsToggle.IsChecked = _fpsOverlayEnabled;

            _saveTimer = new DispatcherTimer();
            _saveTimer.Interval = TimeSpan.FromMilliseconds(1300);
            _saveTimer.Tick += delegate
            {
                _saveTimer.Stop();
                SaveHint.Text = "改动即保存";
                SaveHint.Foreground = (Brush)FindResource("Muted");
            };

            _gameTimer = new DispatcherTimer();
            _gameTimer.Interval = TimeSpan.FromSeconds(1);
            _gameTimer.Tick += delegate { RefreshGameState(); };
            _gameTimer.Start();

            UpdatePluginChip();
            RefreshGameState();
            NavStart.IsChecked = true;
            if (PagePanel.Children.Count == 0) ShowPage("start");
        }

        // ---------- config helpers ----------
        private void LoadCfg()
        {
            _cfgLines = new List<string>();
            try
            {
                if (File.Exists(Paths.ConfigPath)) _cfgLines.AddRange(File.ReadAllLines(Paths.ConfigPath, Encoding.UTF8));
            }
            catch { }
        }

        private string GetValue(string section, string fallback)
        {
            return IniUtil.GetKey(_cfgLines.ToArray(), section, "Value", fallback);
        }

        private bool GetBool(string section)
        {
            string v = GetValue(section, "0").Trim();
            return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        private void SetCfg(string section, string value)
        {
            IniUtil.SetKey(_cfgLines, section, "Value", value);
            try
            {
                File.WriteAllLines(Paths.ConfigPath, _cfgLines.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                SetStatus("保存配置失败：" + ex.Message, false);
                return;
            }
            FlashSaved();
        }

        private void FlashSaved()
        {
            SaveHint.Text = "已保存 ✓";
            SaveHint.Foreground = (Brush)FindResource("AccentDark");
            _saveTimer.Stop();
            _saveTimer.Start();
        }

        private void SaveUiFromTextBoxes()
        {
            if (_txtGamePath != null) _gamePath = (_txtGamePath.Text ?? "").Trim();
            if (_txtArgs != null) _launchArgs = (_txtArgs.Text ?? "").Trim();
            if (_gamePath.Length > 0 || _launchArgs.Length > 0) Core.SaveUi(_gamePath, _launchArgs);
        }

        private void SyncPresetSelection()
        {
            if (_presetChips == null || _presetChips.Count == 0) return;
            string cur = _txtArgs != null ? (_txtArgs.Text ?? "").Trim() : _launchArgs;
            _presetSync = true;
            for (int i = 0; i < _presetChips.Count; i++)
            {
                _presetChips[i].IsChecked = string.Equals((string)_presetChips[i].Tag, cur, StringComparison.Ordinal);
            }
            _presetSync = false;
        }

        private void OnPresetChecked(object sender, RoutedEventArgs e)
        {
            if (_presetSync) return;
            RadioButton rb = sender as RadioButton;
            if (rb == null || rb.IsChecked != true) return;
            string a = rb.Tag as string;
            if (a == null) return;
            if (_txtArgs != null) _txtArgs.Text = a;
            _launchArgs = a;
            SaveUiFromTextBoxes();
        }

        private void OnArgsTextChanged(object sender, TextChangedEventArgs e)
        {
            _launchArgs = (_txtArgs != null ? _txtArgs.Text : "").Trim();
            SyncPresetSelection();
            SaveUiFromTextBoxes();
        }

        private void UpdatePluginChip()
        {
            string[] arr = _cfgLines.ToArray();
            string name = IniUtil.GetKey(arr, "General", "Name", "FufuLauncher-Plugin");
            string desc = IniUtil.GetKey(arr, "General", "Description", "");
            string ver = IniUtil.GetKey(arr, "General", "Version", "1.7.3");
            string game = "7.3";
            int gi = desc.IndexOf("游戏", StringComparison.Ordinal);
            if (gi >= 0)
            {
                string rest = desc.Substring(gi + 2);
                int end = 0;
                while (end < rest.Length && (char.IsDigit(rest[end]) || rest[end] == '.')) end++;
                if (end > 0) game = rest.Substring(0, end);
            }
            PluginChip.Text = "原神 " + game + " · 插件 " + ver;
        }

        // ---------- page switching ----------
        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            RadioButton rb = sender as RadioButton;
            if (rb == null || rb.Tag == null || PagePanel == null) return;
            ShowPage(rb.Tag.ToString());
        }

        private void ShowPage(string tag)
        {
            SaveUiFromTextBoxes();
            _keyCaptureButton = null;
            _keyCaptureKey = null;
            _keyCaptureOld = null;
            _pageTag = tag;
            PagePanel.Children.Clear();
            _txtGamePath = null;
            _txtArgs = null;
            _presetChips = new List<RadioButton>();
            _presetSync = false;
            if (_bigPulse != null)
            {
                _bigPulse.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _bigPulse.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
            if (_bigBounce != null)
            {
                _bigBounce.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _bigBounce.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
            _bigLaunchButton = null;
            _bigPulse = null;
            _bigBounce = null;
            _fpsOverlayToggle = null;

            switch (tag)
            {
                case "display":
                    PageTitle.Text = "帧率与画面";
                    PageSub.Text = "解帧、垂直同步、渲染精度、雾气、草丛、虚化等画面相关开关。";
                    BuildDisplay();
                    break;
                case "camera":
                    PageTitle.Text = "视角与镜头";
                    PageSub.Text = "大招镜头、广角、镜头偏移、自由视角等。";
                    BuildCamera();
                    break;
                case "gameplay":
                    PageTitle.Text = "玩法与快捷";
                    PageSub.Text = "树脂领取、快捷热键、合成台、UID 与界面等便利功能。";
                    BuildGameplay();
                    break;
                case "advanced":
                    PageTitle.Text = "高级 · DEV";
                    PageSub.Text = "开发者功能与文件信息，普通用户一般不需要动。";
                    BuildAdvanced();
                    break;
                default:
                    PageTitle.Text = "启动";
                    PageSub.Text = "选好游戏路径，点一下就开始；全部功能在左侧分类里。";
                    BuildStart();
                    break;
            }
            string iconName = tag == "display" ? "gem" : tag == "camera" ? "wings" : tag == "gameplay" ? "gift" : tag == "advanced" ? "gear" : "play";
            PageIcon.Source = LoadIcon(iconName);
            TopLaunchButton.Visibility = tag == "start" ? Visibility.Collapsed : Visibility.Visible;
            SetLaunchButtonsBusy(_launching);
            ContentScroll.UpdateLayout();
            ContentScroll.ScrollToTop();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { ContentScroll.ScrollToTop(); }));
        }

        // ---------- UI helpers ----------
        private static BitmapImage LoadIcon(string name)
        {
            return new BitmapImage(new Uri("pack://application:,,,/Assets/icons/" + name + ".png"));
        }

        private static Image MakeIcon(string name, double size)
        {
            Image img = new Image();
            img.Source = LoadIcon(name);
            img.Width = size;
            img.Height = size;
            img.Stretch = Stretch.Uniform;
            img.VerticalAlignment = VerticalAlignment.Center;
            img.HorizontalAlignment = HorizontalAlignment.Center;
            img.IsHitTestVisible = false;
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            return img;
        }

        private StackPanel MakeHeader(string title, string subtitle, string iconName)
        {
            StackPanel head = new StackPanel();
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            if (!string.IsNullOrEmpty(iconName))
            {
                Image ic = MakeIcon(iconName, 26);
                ic.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(ic);
            }
            row.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("CardTitle"), VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(row);
            if (!string.IsNullOrEmpty(subtitle))
            {
                head.Children.Add(new TextBlock { Text = subtitle, Style = (Style)FindResource("RowDesc"), Margin = new Thickness(36, 0, 0, 6) });
            }
            return head;
        }

        private void AddCard(string title, string subtitle, string iconName, params UIElement[] rows)
        {
            Border card = new Border { Style = (Style)FindResource("Card") };
            StackPanel sp = new StackPanel();
            sp.Children.Add(MakeHeader(title, subtitle, iconName));
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] != null) sp.Children.Add(rows[i]);
            }
            card.Child = sp;
            PagePanel.Children.Add(card);
        }

        private FrameworkElement Row(string title, string desc, FrameworkElement control)
        {
            Grid g = new Grid { Margin = new Thickness(0, 7, 0, 7) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
            left.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("RowTitle") });
            if (!string.IsNullOrEmpty(desc)) left.Children.Add(new TextBlock { Text = desc, Style = (Style)FindResource("RowDesc") });
            Grid.SetColumn(left, 0);
            g.Children.Add(left);
            control.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(control, 1);
            g.Children.Add(control);
            return g;
        }

        private FrameworkElement InfoRow(string title, string value)
        {
            TextBlock v = new TextBlock
            {
                Text = value,
                FontSize = 12,
                Foreground = (Brush)FindResource("Text"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Right,
                MaxWidth = 430,
                VerticalAlignment = VerticalAlignment.Center
            };
            return Row(title, null, v);
        }

        private TextBox MakeTextBox(string text, double width)
        {
            TextBox tb = new TextBox();
            tb.Text = text ?? "";
            if (width > 0) tb.Width = width;
            tb.BorderThickness = new Thickness(0);
            tb.Background = Brushes.Transparent;
            tb.Foreground = (Brush)FindResource("Text");
            tb.CaretBrush = (Brush)FindResource("Accent");
            tb.FontSize = 13;
            tb.Padding = new Thickness(2, 4, 2, 4);
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            return tb;
        }

        private Border MakeFieldBorder(TextBox tb)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = (Brush)FindResource("FieldBg"),
                BorderBrush = (Brush)FindResource("FieldBorder"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 3, 9, 3),
                VerticalAlignment = VerticalAlignment.Center,
                MinHeight = 36
            };
            b.Child = tb;
            return b;
        }

        // ---------- setting controls ----------
        private FrameworkElement BoolControl(string key)
        {
            ToggleButton t = new ToggleButton();
            t.Style = (Style)FindResource("CuteToggle");
            t.IsChecked = GetBool(key);
            t.Tag = key;
            AutomationProperties.SetName(t, key);
            t.Click += delegate
            {
                ToggleButton tb = (ToggleButton)t;
                SetCfg((string)tb.Tag, tb.IsChecked == true ? "1" : "0");
            };
            return t;
        }

        private FrameworkElement ValueControl(string key, string kind, double min, double max, string unit)
        {
            string cur = GetValue(key, kind == "int" ? "0" : "0");
            TextBox tb = MakeTextBox(cur, 78);
            AutomationProperties.SetName(tb, key);
            Border box = MakeFieldBorder(tb);
            tb.LostFocus += delegate { CommitNumber(key, kind, min, max, tb); };
            tb.KeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Enter)
                {
                    CommitNumber(key, kind, min, max, tb);
                    Keyboard.ClearFocus();
                    ke.Handled = true;
                }
            };
            if (!string.IsNullOrEmpty(unit))
            {
                StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                sp.Children.Add(box);
                sp.Children.Add(new TextBlock
                {
                    Text = unit,
                    FontSize = 11,
                    Foreground = (Brush)FindResource("Muted"),
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                return sp;
            }
            return box;
        }

        private void CommitNumber(string key, string kind, double min, double max, TextBox tb)
        {
            string raw = (tb.Text ?? "").Trim();
            double val;
            bool ok;
            if (kind == "int")
            {
                int n;
                ok = int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out n);
                val = n;
            }
            else
            {
                ok = double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
            }
            if (!ok)
            {
                tb.Text = GetValue(key, "0");
                SetStatus("数值格式不对，已还原。", false);
                return;
            }
            if (val < min) val = min;
            if (val > max) val = max;
            string norm = kind == "int"
                ? ((int)Math.Round(val)).ToString(CultureInfo.InvariantCulture)
                : val.ToString("0.##", CultureInfo.InvariantCulture);
            tb.Text = norm;
            SetCfg(key, norm);
        }

        private FrameworkElement TextControl(string key, double width)
        {
            string cur = GetValue(key, "");
            TextBox tb = MakeTextBox(cur, width);
            AutomationProperties.SetName(tb, key);
            Border box = MakeFieldBorder(tb);
            tb.LostFocus += delegate { SetCfg(key, (tb.Text ?? "").Trim()); };
            tb.KeyDown += delegate (object s, KeyEventArgs ke)
            {
                if (ke.Key == Key.Enter)
                {
                    SetCfg(key, (tb.Text ?? "").Trim());
                    Keyboard.ClearFocus();
                    ke.Handled = true;
                }
            };
            return box;
        }

        private FrameworkElement KeyControl(string key)
        {
            int vk = 0;
            int.TryParse(GetValue(key, "0"), out vk);
            Button b = new Button();
            b.Style = (Style)FindResource("GhostButton");
            b.Content = KeyName(vk);
            b.Padding = new Thickness(14, 6, 14, 6);
            b.MinWidth = 96;
            b.FontSize = 12.5;
            b.Tag = key;
            AutomationProperties.SetName(b, key);
            b.Click += delegate { StartKeyCapture(key, b); };
            return b;
        }

        private void StartKeyCapture(string key, Button b)
        {
            if (_keyCaptureButton != null) CancelKeyCapture();
            _keyCaptureButton = b;
            _keyCaptureKey = key;
            _keyCaptureOld = b.Content;
            b.Content = "请按键…";
            b.Foreground = (Brush)FindResource("AccentDark");
        }

        private void CancelKeyCapture()
        {
            if (_keyCaptureButton != null)
            {
                _keyCaptureButton.Content = _keyCaptureOld;
                _keyCaptureButton.Foreground = _ghostFg;
            }
            _keyCaptureButton = null;
            _keyCaptureKey = null;
            _keyCaptureOld = null;
        }

        private static string KeyName(int vk)
        {
            if (vk <= 0) return "未设置";
            if (vk >= 112 && vk <= 123) return "F" + (vk - 111);
            if (vk >= 65 && vk <= 90) return ((char)vk).ToString();
            if (vk >= 48 && vk <= 57) return ((char)vk).ToString();
            switch (vk)
            {
                case 8: return "Backspace";
                case 9: return "Tab";
                case 13: return "Enter";
                case 27: return "Esc";
                case 32: return "Space";
                case 33: return "PageUp";
                case 34: return "PageDown";
                case 35: return "End";
                case 36: return "Home";
                case 45: return "Insert";
                case 46: return "Delete";
                case 20: return "CapsLock";
                case 144: return "NumLock";
                case 145: return "ScrollLock";
                case 192: return "`";
                case 189: return "-";
                case 187: return "=";
                case 219: return "[";
                case 221: return "]";
                case 220: return "\\";
                case 186: return ";";
                case 222: return "'";
                case 188: return ",";
                case 190: return ".";
                case 191: return "/";
            }
            return "VK " + vk;
        }

        // ---------- pages ----------
        private void BuildStart()
        {
            Border card = new Border { Style = (Style)FindResource("Card") };
            StackPanel left = new StackPanel();
            left.Children.Add(MakeHeader("开始游戏", null, "wink_head"));

            left.Children.Add(new TextBlock { Text = "游戏路径", FontSize = 11, Foreground = (Brush)FindResource("Muted"), Margin = new Thickness(0, 4, 0, 0) });
            Grid gpRow = new Grid { Margin = new Thickness(0, 5, 0, 6) };
            gpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtGamePath = MakeTextBox(_gamePath, 0);
            _txtGamePath.FontSize = 12.5;
            AutomationProperties.SetName(_txtGamePath, "GamePath");
            gpRow.Children.Add(MakeFieldBorder(_txtGamePath));
            Button browse = new Button();
            browse.Style = (Style)FindResource("GhostButton");
            browse.Content = "浏览...";
            browse.Padding = new Thickness(14, 7, 14, 7);
            browse.Margin = new Thickness(8, 0, 0, 0);
            browse.FontSize = 12.5;
            browse.Click += OnBrowseClick;
            Grid.SetColumn(browse, 1);
            gpRow.Children.Add(browse);
            left.Children.Add(gpRow);

            Grid lpRow = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            lpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            lpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock lpLabel = new TextBlock { Text = "额外启动参数", FontSize = 11, Foreground = (Brush)FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center };
            lpLabel.ToolTip = "会附加在游戏 exe 后面作为命令行参数；留空则按游戏自身设置启动。右侧是常用预设，也可以在下面输入自定义参数。";
            lpRow.Children.Add(lpLabel);
            StackPanel chips = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            string[] presetNames = new string[] { "全屏", "无边框", "1600×900", "1280×720", "默认" };
            string[] presetArgs = new string[]
            {
                "-screen-fullscreen 1",
                "-screen-fullscreen 0 -popupwindow",
                "-screen-fullscreen 0 -screen-width 1600 -screen-height 900",
                "-screen-fullscreen 0 -screen-width 1280 -screen-height 720",
                ""
            };
            _presetChips = new List<RadioButton>();
            for (int i = 0; i < presetNames.Length; i++)
            {
                RadioButton chip = new RadioButton();
                chip.Style = (Style)FindResource("Chip");
                chip.Content = presetNames[i];
                chip.GroupName = "argsPreset";
                chip.Tag = presetArgs[i];
                chip.ToolTip = presetArgs[i].Length == 0 ? "留空：按游戏自己的设置启动" : presetArgs[i];
                chip.Checked += OnPresetChecked;
                _presetChips.Add(chip);
                chips.Children.Add(chip);
            }
            Grid.SetColumn(chips, 1);
            lpRow.Children.Add(chips);
            left.Children.Add(lpRow);

            _txtArgs = MakeTextBox(_launchArgs, 0);
            _txtArgs.FontSize = 12.5;
            _txtArgs.TextChanged += OnArgsTextChanged;
            AutomationProperties.SetName(_txtArgs, "LaunchArgs");
            Border argsBox = MakeFieldBorder(_txtArgs);
            argsBox.Margin = new Thickness(0, 5, 0, 10);
            left.Children.Add(argsBox);
            SyncPresetSelection();

            Button big = new Button();
            big.Style = (Style)FindResource("PrimaryButton");
            big.Content = "原神启动！";
            big.Padding = new Thickness(24, 13, 24, 13);
            big.FontSize = 14.5;
            big.HorizontalAlignment = HorizontalAlignment.Left;
            big.Click += Launch_Click;
            left.Children.Add(big);

            _bigLaunchButton = big;
            _bigPulse = new ScaleTransform(1, 1);
            _bigBounce = new ScaleTransform(1, 1);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_bigPulse);
            tg.Children.Add(_bigBounce);
            big.RenderTransform = tg;
            big.RenderTransformOrigin = new Point(0.5, 0.5);
            StartBreathing();

            card.Child = left;
            PagePanel.Children.Add(card);

            AddCard("快速开关", null, "star",
                Row("解锁帧率限制", null, BoolControl("FpsUnlock")),
                Row("目标帧率", null, ValueControl("TargetFps", "int", 30, 480, "FPS")),
                Row("禁用垂直同步", null, BoolControl("VSync")),
                Row("移除大招动画镜头（放Q不拉镜头）", null, BoolControl("DisableCameraMove")),
                Row("解帧防弹窗", null, BoolControl("PreventDetectionPopup")));

            StackPanel tipRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 0, 0) };
            tipRow.Children.Add(MakeIcon("heart_outline", 16));
            tipRow.Children.Add(new TextBlock
            {
                Text = "改动即时保存；插件本体与注入模块都在本目录，删掉本目录即可恢复原样。",
                FontSize = 11,
                Foreground = (Brush)FindResource("Muted"),
                Margin = new Thickness(6, 0, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            PagePanel.Children.Add(tipRow);
        }

        private void BuildDisplay()
        {
            AddCard("帧率", null, "play",
                Row("解锁帧率限制", "解除 60 帧上限（与「目标帧率」配合）", BoolControl("FpsUnlock")),
                Row("目标帧率", "默认 120；屏幕 144Hz 可设 144", ValueControl("TargetFps", "int", 30, 480, "FPS")),
                Row("禁用垂直同步", "配合解帧，避免被垂直同步限制", BoolControl("VSync")),
                Row("解帧防弹窗", "减少解帧相关的弹窗提示", BoolControl("PreventDetectionPopup")),
                Row("显示 FPS 悬浮窗（FPS / CPU / GPU）", "游戏内左上角显示帧率；关掉启动器后悬浮窗会一起消失", FpsOverlayControl()));

            AddCard("渲染", null, "gem",
                Row("游戏渲染精度调整", "开启后可自定义渲染精度", BoolControl("LowRenderScale")),
                Row("目标渲染精度（0.01 下限）", "1.00 为原始；调低可减轻显卡压力", ValueControl("RenderScaleValue", "float", 0.01, 2.0, "")),
                Row("禁用雾气效果", "关闭场景雾气", BoolControl("DisableFog")),
                Row("反角色虚化", "角色靠近镜头/遮挡时不再虚化", BoolControl("DisableCharFade")),
                Row("隐藏草地", "隐藏场景中的草地", BoolControl("HideGrass")),
                Row("无差别隐藏草", "配合「隐藏草地」，更彻底地隐藏", BoolControl("HideGrassIndiscriminate")),
                Row("禁用下水遮罩", "去掉水下画面的遮罩效果", BoolControl("DisableUnderwaterMask")));

            AddCard("界面与其它", null, "speech",
                Row("启用手机端UI模式", "使用移动端风格界面", BoolControl("TouchScreen")),
                Row("启用派蒙跟随", "让派蒙跟随显示", BoolControl("EnablePaimonFollow")),
                Row("隐藏任务横幅", "隐藏任务提示横幅", BoolControl("HideQuestBanner")),
                Row("反和谐", "恢复部分被和谐的内容（按需开启）", BoolControl("EnableAntiCensor")));
        }

        private void BuildCamera()
        {
            AddCard("大招与镜头", null, "crown",
                Row("移除大招动画镜头（放Q不拉镜头）", "禁用大招动画的镜头移动；不是删掉整个特写动画", BoolControl("DisableCameraMove")),
                Row("禁用视角输入平滑", "视角转动更跟手", BoolControl("DisableCameraSmooth")),
                Row("禁用镜头平滑过渡", "切换镜头时不再平滑过渡", BoolControl("DisableCameraBlend")),
                Row("禁用镜头碰撞处理", "镜头不再被场景阻挡", BoolControl("DisableCameraCollision")),
                Row("启用镜头距离上限修改", "拉远镜头距离上限", BoolControl("EnableCameraDistance")),
                Row("镜头上限距离（默认 6.0）", "配合上一项使用", ValueControl("CameraMaxDistance", "float", 1, 50, "")));

            AddCard("广角", null, "star",
                Row("启用广角修改", "修改游戏视野广角", BoolControl("FovUnlock")),
                Row("自定义广角数值", "默认 90；范围 30~180", ValueControl("FovValue", "float", 30, 180, "°")),
                Row("广角特殊视角修复", "修复改广角后部分特殊视角问题", BoolControl("FovLimitCheck")));

            AddCard("镜头偏移", null, "gear",
                Row("启用镜头偏移", "手动调整镜头位置", BoolControl("EnableCameraOffset")),
                Row("镜头偏移开关键", "按一下切换开启/关闭", KeyControl("CameraOffsetKey")),
                Row("镜头 X / 左右偏移", "范围 -5.0 ~ 5.0", ValueControl("CameraOffsetX", "float", -5, 5, "")),
                Row("镜头 Y / 垂直偏移", "范围 -1.5 ~ 5.0", ValueControl("CameraOffsetY", "float", -1.5, 5, "")),
                Row("镜头 Z / 前后偏移", "范围 -3.0 ~ 5.0", ValueControl("CameraOffsetZ", "float", -3, 5, "")));

            AddCard("自由视角", null, "wings",
                Row("启用自由视角", "脱离角色移动的拍照/观察视角", BoolControl("EnableFreeCam")),
                Row("自由视角开关键", "切换自由视角", KeyControl("FreeCamKey")),
                Row("锁定/解锁视角", "锁定当前视角", KeyControl("FreeCamLockKey")),
                Row("自由视角标准速度", "默认 8.00", ValueControl("FreeCamMoveSpeed", "float", 0.1, 50, "")),
                Row("自由视角加速度", "默认 3.00", ValueControl("FreeCamSprintMult", "float", 0.1, 20, "")),
                Row("自由视角镜头灵敏度", "默认 0.12", ValueControl("FreeCamMouseSensitivity", "float", 0.01, 2, "")));
        }

        private void BuildGameplay()
        {
            AddCard("树脂领取", "自动确认使用对应树脂/原石领取奖励（按需开启）。", "gift",
                Row("使用原粹树脂领取奖励", null, BoolControl("ResinItem000106")),
                Row("使用原石领取奖励", "注意：会用原石，开启前确认", BoolControl("ResinItem000201")),
                Row("使用脆弱树脂领取奖励", null, BoolControl("ResinItem107009")),
                Row("使用须臾树脂领取奖励", null, BoolControl("ResinItem107012")),
                Row("使用浓缩树脂领取奖励", null, BoolControl("ResinItem220007")));

            AddCard("快捷功能", null, "bell",
                Row("启用合成台重定向", "快捷打开合成台", BoolControl("RedirectCraft")),
                Row("合成台热键", "默认 F12", KeyControl("CraftKey")),
                Row("移除队伍打开加载条", "打开队伍界面时去掉加载条", BoolControl("RemoveTeamAnim")),
                Row("启用秘境内跳转地图", "秘境中可直接打开地图跳转", BoolControl("EnableDomainMap")),
                Row("快速调整时间", "快速切换游戏内时间", BoolControl("ClockSpeedup")),
                Row("快捷打开烹饪界面", null, BoolControl("AutoCook")),
                Row("烹饪界面快捷键", "默认 F10", KeyControl("AutoCookKey")),
                Row("快捷打开探索派遣界面", null, BoolControl("AutoExpedition")),
                Row("探索派遣界面快捷键", "默认 F9", KeyControl("AutoExpeditionKey")),
                Row("配置重载热键", "改完配置按一下热重载（默认 F11）", KeyControl("ToggleKey")));

            AddCard("界面与显示", null, "speech",
                Row("启用始终系统指针样式", "鼠标保持系统指针样式", BoolControl("UseSystemCursor")),
                Row("启用自定义窗口标题", "自定义游戏窗口标题", BoolControl("EnableCustomTitle")),
                Row("自定义标题内容", "窗口标题文字", TextControl("CustomTitleText", 150)),
                Row("禁用伤害跳字显示", "隐藏伤害数字", BoolControl("DisableDamageText")),
                Row("启用伤害跳字颜色修改", "自定义伤害数字颜色", BoolControl("EnableRainbowDamage")),
                Row("伤害跳字模式", "0 = 动态循环，1 = 固定颜色", ValueControl("RainbowDamageMode", "int", 0, 1, "")),
                Row("固定颜色索引", "0 ~ 7", ValueControl("RainbowFixedColorIdx", "int", 0, 7, "")),
                Row("隐藏右下角UID", null, BoolControl("HideUID")),
                Row("隐藏 ESC 资料页 UID", null, BoolControl("HideProfileUID")),
                Row("隐藏 ESC 资料页生日", null, BoolControl("HideProfileBirthday")));
        }

        private void BuildAdvanced()
        {
            AddCard("开发者功能 · DEV", "以下为开发者使用的功能，普通用户不建议开启；[DEV] 说明：普通用户无法使用。", "gear",
                Row("启用调试窗口（DEV）", "打开插件调试窗口", BoolControl("DebugConsole")),
                Row("DumpOffsets（DEV）", "导出偏移到 offsets.txt", BoolControl("DumpOffsets")));

            string[] arr = _cfgLines.ToArray();
            string name = IniUtil.GetKey(arr, "General", "Name", "-");
            string ver = IniUtil.GetKey(arr, "General", "Version", "-");
            string desc = IniUtil.GetKey(arr, "General", "Description", "-");
            string dev = IniUtil.GetKey(arr, "General", "Developer", "-");
            string file = IniUtil.GetKey(arr, "General", "File", "-");

            AddCard("插件与文件", null, "scroll",
                InfoRow("插件", name + "  v" + ver),
                InfoRow("说明", desc),
                InfoRow("开发者", dev),
                InfoRow("插件文件", file),
                InfoRow("注入模块", "Launcher.dll（本地编译）"),
                InfoRow("配置文件", Paths.ConfigPath),
                InfoRow("注入日志", Path.Combine(Paths.BaseDir, "Launcher.log")));

            TextBlock note = new TextBlock
            {
                Text = "插件页的全部开关都保留在这里；改动即时写入 config.ini，启动时由 Launcher.dll 注入插件并生效。若想临时禁用某个开关，直接关掉对应的粉色小开关即可。",
                FontSize = 11,
                Foreground = (Brush)FindResource("Muted"),
                Margin = new Thickness(6, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            PagePanel.Children.Add(note);
        }

        // ---------- actions ----------
        private void OnBrowseClick(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = "选择原神程序";
            dlg.Filter = "原神程序 (YuanShen.exe;GenshinImpact.exe)|YuanShen.exe;GenshinImpact.exe|可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*";
            dlg.CheckFileExists = true;
            try
            {
                string dir = Path.GetDirectoryName((_txtGamePath != null ? _txtGamePath.Text : _gamePath).Trim());
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
            }
            catch { }
            if (dlg.ShowDialog(this) == true)
            {
                if (_txtGamePath != null) _txtGamePath.Text = dlg.FileName;
                _gamePath = dlg.FileName;
            }
        }

        private void Launch_Click(object sender, RoutedEventArgs e)
        {
            // 防连点：正在启动/冷却期间直接忽略（按钮同时会被禁用）
            if (_launching) return;
            _launching = true;
            Button clicked = sender as Button;
            if (clicked != null && clicked == _bigLaunchButton) PlayLaunchBounce();
            SetLaunchButtonsBusy(true);

            DispatcherTimer starter = new DispatcherTimer();
            starter.Interval = TimeSpan.FromMilliseconds(170);
            starter.Tick += delegate
            {
                starter.Stop();
                try { DoLaunch(); }
                finally { StartCooldown(); }
            };
            starter.Start();
        }

        private void DoLaunch()
        {
            SaveUiFromTextBoxes();
            string gp = (_gamePath ?? "").Trim().Trim('"');
            if (gp.Length == 0)
            {
                SetStatus("请先选择游戏程序。", false);
                CuteDialog.Info(this, "question", "还没选游戏程序", "请先在「启动」页点「浏览...」，选择 YuanShen.exe。", "好的");
                return;
            }
            if (!File.Exists(gp))
            {
                SetStatus("找不到游戏程序。", false);
                CuteDialog.Info(this, "sleepy_creature", "找不到游戏程序",
                    "这个路径下没有 YuanShen.exe：\n" + gp + "\n\n点「浏览...」重新选一下吧。", "好的");
                return;
            }
            Process running = Core.FindGame();
            if (running != null)
            {
                bool restart = CuteDialog.Confirm(this, "question", "游戏已经在运行了",
                    "检测到原神正在运行（PID " + running.Id + "）。\n要结束当前游戏并重新启动吗？重启后会重新注入插件，FPS 悬浮窗也会跟着回来。",
                    "结束并重启", "取消");
                if (!restart)
                {
                    SetStatus("已取消启动。", false);
                    return;
                }
                Core.KillGame();
                Thread.Sleep(1200);
            }
            SetStatus("正在启动并注入插件…", true);
            string msg;
            int rc = Core.Launch(gp, _launchArgs, out msg);
            SetStatus(msg, rc == 0);
            if (rc != 0)
            {
                CuteDialog.Info(this, "sleepy_creature", "启动没成功", msg, "好的");
            }
            RefreshGameState();
        }

        // 启动按钮：轻微呼吸 + 点击回弹 + 启动中锁定
        private void StartBreathing()
        {
            if (_bigPulse == null) return;
            DoubleAnimation ax = new DoubleAnimation(1.0, 1.028, TimeSpan.FromMilliseconds(900));
            ax.AutoReverse = true;
            ax.RepeatBehavior = RepeatBehavior.Forever;
            ax.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            DoubleAnimation ay = new DoubleAnimation(1.0, 1.028, TimeSpan.FromMilliseconds(900));
            ay.AutoReverse = true;
            ay.RepeatBehavior = RepeatBehavior.Forever;
            ay.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            _bigPulse.BeginAnimation(ScaleTransform.ScaleXProperty, ax);
            _bigPulse.BeginAnimation(ScaleTransform.ScaleYProperty, ay);
        }

        private static DoubleAnimationUsingKeyFrames MakeBounceAnimation()
        {
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
            a.Duration = TimeSpan.FromMilliseconds(380);
            a.KeyFrames.Add(new EasingDoubleKeyFrame(0.93, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(190))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(380))));
            return a;
        }

        private void PlayLaunchBounce()
        {
            if (_bigBounce == null) return;
            _bigBounce.BeginAnimation(ScaleTransform.ScaleXProperty, MakeBounceAnimation());
            _bigBounce.BeginAnimation(ScaleTransform.ScaleYProperty, MakeBounceAnimation());
        }

        private void SetLaunchButtonsBusy(bool busy)
        {
            if (TopLaunchButton != null)
            {
                TopLaunchButton.IsEnabled = !busy;
                TopLaunchButton.Content = busy ? "启动中…" : "启动游戏";
            }
            if (_bigLaunchButton != null)
            {
                _bigLaunchButton.IsEnabled = !busy;
                _bigLaunchButton.Content = busy ? "启动中…" : "原神启动！";
            }
        }

        private void StartCooldown()
        {
            if (_cooldownTimer == null)
            {
                _cooldownTimer = new DispatcherTimer();
                _cooldownTimer.Interval = TimeSpan.FromMilliseconds(950);
                _cooldownTimer.Tick += delegate
                {
                    _cooldownTimer.Stop();
                    _launching = false;
                    SetLaunchButtonsBusy(false);
                };
            }
            _cooldownTimer.Stop();
            _cooldownTimer.Start();
        }

        // FPS 悬浮窗（沿用 FufuLauncher 的 ETW + 置顶透明窗实现；随启动器一起退出）
        private FrameworkElement FpsOverlayControl()
        {
            ToggleButton t = new ToggleButton();
            t.Style = (Style)FindResource("CuteToggle");
            t.IsChecked = _fpsOverlayEnabled;
            AutomationProperties.SetName(t, "FpsOverlay");
            t.Click += FpsOverlayToggle_Click;
            _fpsOverlayToggle = t;
            return t;
        }

        private void FpsOverlayToggle_Click(object sender, RoutedEventArgs e)
        {
            ToggleButton tb = sender as ToggleButton;
            if (tb == null) return;
            bool on = tb.IsChecked == true;
            _fpsOverlayEnabled = on;
            Core.SetUi("FpsOverlay", on ? "1" : "0");
            if (SidebarFpsToggle != null && SidebarFpsToggle.IsChecked != on) SidebarFpsToggle.IsChecked = on;
            if (_fpsOverlayToggle != null && _fpsOverlayToggle != tb && _fpsOverlayToggle.IsChecked != on) _fpsOverlayToggle.IsChecked = on;
            FlashSaved();
            SyncFpsOverlay(true);
        }

        private void SyncFpsOverlay(bool verbose)
        {
            try
            {
                Process p = Core.FindGame();
                if (_fpsOverlayEnabled && p != null)
                {
                    if (!FpsOverlayService.Instance.IsRunning)
                    {
                        FpsOverlayService.Instance.StartOverlay(p.Id);
                        if (verbose) SetStatus("FPS 悬浮窗已开启（PID " + p.Id + "）。", true);
                    }
                }
                else if (FpsOverlayService.Instance.IsRunning)
                {
                    FpsOverlayService.Instance.StopOverlay();
                    if (verbose) SetStatus("FPS 悬浮窗已关闭。", true);
                }
                else if (verbose && _fpsOverlayEnabled && p == null)
                {
                    SetStatus("游戏未运行；启动后会自动显示 FPS 悬浮窗。", true);
                }
            }
            catch (Exception ex)
            {
                if (verbose) SetStatus("FPS 悬浮窗开启失败：" + ex.Message, false);
                try
                {
                    File.AppendAllText(Path.Combine(Paths.BaseDir, "fps_overlay_error.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + ex.Message + Environment.NewLine);
                }
                catch { }
            }
        }

        private void EndGame_Click(object sender, RoutedEventArgs e)
        {
            if (Core.FindGame() == null)
            {
                SetStatus("当前没有运行中的游戏进程。", false);
                return;
            }
            Core.KillGame();
            Thread.Sleep(800);
            SetStatus("已结束游戏进程。", true);
            RefreshGameState();
        }

        private void OpenDir_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("explorer.exe", "\"" + Paths.BaseDir.TrimEnd('\\') + "\"");
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch { }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void RefreshGameState()
        {
            Process p = Core.FindGame();
            if (p != null)
            {
                StatusDot.Fill = (Brush)FindResource("Green");
                StatusText.Text = "运行中 · PID " + p.Id;
            }
            else
            {
                StatusDot.Fill = (Brush)FindResource("Muted");
                StatusText.Text = "未运行";
            }
            SyncFpsOverlay(false);
        }

        private void SetStatus(string text, bool ok)
        {
            StatusMsg.Text = text;
            StatusMsg.Foreground = ok ? (Brush)FindResource("Green") : (Brush)FindResource("AccentDark");
        }

        // ---------- keyboard capture ----------
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_keyCaptureButton == null) return;
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                CancelKeyCapture();
                e.Handled = true;
                return;
            }
            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk <= 0)
            {
                e.Handled = true;
                return;
            }
            string k = _keyCaptureKey;
            _keyCaptureButton.Content = KeyName(vk);
            _keyCaptureButton.Foreground = _ghostFg;
            _keyCaptureButton = null;
            _keyCaptureKey = null;
            _keyCaptureOld = null;
            SetCfg(k, vk.ToString(CultureInfo.InvariantCulture));
            e.Handled = true;
        }

        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_keyCaptureButton != null && !_keyCaptureButton.IsMouseOver) CancelKeyCapture();
        }

        protected override void OnClosed(EventArgs e)
        {
            try
            {
                if (FpsOverlayService.Instance.IsRunning) FpsOverlayService.Instance.StopOverlay();
            }
            catch { }
            try
            {
                SaveUiFromTextBoxes();
                File.WriteAllLines(Paths.ConfigPath, _cfgLines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
            if (_gameTimer != null) _gameTimer.Stop();
            if (_saveTimer != null) _saveTimer.Stop();
            base.OnClosed(e);
        }
    }
}
