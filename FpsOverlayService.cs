using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using Microsoft.Diagnostics.Tracing.Session;

namespace FufuConsole
{
    /// <summary>
    /// FPS 悬浮窗数据引擎：ETW 抓 DXGI Present 事件算帧率 + CPU/GPU 占用（思路沿用 FufuLauncher，MIT）。
    /// 展示由 FpsOverlayWindow（WPF 圆角小卡片）负责。
    /// </summary>
    public class FpsOverlayService
    {
        private static FpsOverlayService _instance;
        public static FpsOverlayService Instance => _instance ??= new FpsOverlayService();

        private bool _isRunning;
        private int _targetPid;
        private TraceEventSession _etwSession;
        private Thread _etwThread;
        private Thread _statsThread;
        private int _etwFrameCount;
        private float _currentCpu;
        private float _currentGpu = -1;
        private FpsOverlayWindow _window;
        private readonly object _windowLock = new object();
        private readonly string _logFilePath = Path.Combine(AppContext.BaseDirectory, "fps_overlay_debug.log");

        public bool IsRunning => _isRunning;
        public float CurrentCpu => _currentCpu;
        public float CurrentGpu => _currentGpu;

        public int TakeFps()
        {
            return Interlocked.Exchange(ref _etwFrameCount, 0);
        }

        public void Log(string message)
        {
            string formatted = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "] " + message;
            try { File.AppendAllText(_logFilePath, formatted + Environment.NewLine); } catch { }
        }

        public bool IsAdministrator()
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        public void StartOverlay(int targetProcessId)
        {
            if (_isRunning) return;
            if (!IsAdministrator()) throw new UnauthorizedAccessException("StartOverlay requires Administrator privileges.");

            try { File.WriteAllText(_logFilePath, "--- Log Initialization (Target PID: " + targetProcessId + ") ---" + Environment.NewLine); } catch { }

            CleanupStaleSessions();

            _targetPid = targetProcessId;
            _currentCpu = 0;
            _currentGpu = -1;
            Interlocked.Exchange(ref _etwFrameCount, 0);
            _isRunning = true;
            Log("StartOverlay triggered, Target PID: " + _targetPid);

            _etwThread = new Thread(MonitorEtwEvents);
            _etwThread.IsBackground = true;
            _etwThread.Start();

            _statsThread = new Thread(MonitorSystemStats);
            _statsThread.IsBackground = true;
            _statsThread.Start();

            ShowWindowOnUiThread();
        }

        public void StopOverlay()
        {
            if (!_isRunning) return;
            _isRunning = false;
            Log("StopOverlay triggered, cleaning up resources.");
            CloseWindowOnUiThread();
            try
            {
                _etwSession?.Stop();
                _etwSession?.Dispose();
            }
            catch (Exception ex)
            {
                Log("ETW Session cleanup exception: " + ex.Message);
            }
            _etwSession = null;
        }

        private void ShowWindowOnUiThread()
        {
            try
            {
                Application app = Application.Current;
                if (app == null) return;
                app.Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (!_isRunning) return;
                    lock (_windowLock)
                    {
                        if (_window != null) return;
                        FpsOverlayWindow w = new FpsOverlayWindow(this);
                        _window = w;
                        w.Closed += delegate { lock (_windowLock) { if (ReferenceEquals(_window, w)) _window = null; } };
                        w.Show();
                    }
                }));
            }
            catch (Exception ex)
            {
                Log("Show overlay window failed: " + ex.Message);
            }
        }

        private void CloseWindowOnUiThread()
        {
            FpsOverlayWindow w;
            lock (_windowLock) { w = _window; _window = null; }
            if (w == null) return;
            try
            {
                Application app = Application.Current;
                if (app == null) return;
                app.Dispatcher.BeginInvoke(new Action(delegate { try { w.Close(); } catch { } }));
            }
            catch { }
        }

        private void CleanupStaleSessions()
        {
            try
            {
                foreach (string name in TraceEventSession.GetActiveSessionNames())
                {
                    if (string.IsNullOrEmpty(name) || !name.StartsWith("LinneaFpsEtwSession_", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        TraceEventSession stale = new TraceEventSession(name);
                        stale.Stop();
                        stale.Dispose();
                        Log("Stale ETW session stopped: " + name);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private void MonitorEtwEvents()
        {
            Log("ETW DXGI Monitor Thread Started.");
            try
            {
                string sessionName = "LinneaFpsEtwSession_" + Guid.NewGuid().ToString("N");
                TraceEventSession session = new TraceEventSession(sessionName);
                _etwSession = session;
                Guid dxgiProviderId = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
                session.EnableProvider(dxgiProviderId);
                int targetPid = _targetPid;
                session.Source.Dynamic.All += (data) =>
                {
                    try
                    {
                        if (data.ProcessID == targetPid &&
                            ((int)data.ID == 42 || string.Equals(data.EventName, "DXGIPresent/Start", StringComparison.OrdinalIgnoreCase)))
                        {
                            Interlocked.Increment(ref _etwFrameCount);
                        }
                    }
                    catch { }
                };
                session.Source.Process();
            }
            catch (Exception ex)
            {
                Log("ETW Monitor initialization failed: " + ex.Message);
            }
            Log("ETW DXGI Monitor Thread Exited.");
        }

        private void MonitorSystemStats()
        {
            Log("Hardware Stats Monitor Thread Started.");
            Dictionary<string, PerformanceCounter> gpuCounters = new Dictionary<string, PerformanceCounter>();
            PerformanceCounterCategory gpuCategory = null;
            ulong lastIdleTime = 0;
            ulong lastSystemTime = 0;

            try
            {
                gpuCategory = new PerformanceCounterCategory("GPU Engine");
                Log("GPU Engine Category initialized.");
            }
            catch (Exception ex)
            {
                Log("GPU Engine initialization exception (GPU will show N/A): " + ex.Message);
            }

            while (_isRunning)
            {
                try
                {
                    bool alive = true;
                    try
                    {
                        Process proc = Process.GetProcessById(_targetPid);
                        if (proc == null || proc.HasExited) alive = false;
                    }
                    catch { alive = false; }
                    if (!alive)
                    {
                        Log("Target process exited, terminating monitor.");
                        StopOverlay();
                        break;
                    }

                    FILETIME idle;
                    FILETIME kernel;
                    FILETIME user;
                    if (GetSystemTimes(out idle, out kernel, out user))
                    {
                        ulong currentIdle = ((ulong)idle.dwHighDateTime << 32) | idle.dwLowDateTime;
                        ulong currentSystem = (((ulong)kernel.dwHighDateTime << 32) | kernel.dwLowDateTime) +
                                              (((ulong)user.dwHighDateTime << 32) | user.dwLowDateTime);
                        if (lastSystemTime != 0)
                        {
                            ulong sysDiff = currentSystem - lastSystemTime;
                            ulong idleDiff = currentIdle - lastIdleTime;
                            if (sysDiff > 0) _currentCpu = (float)((sysDiff - idleDiff) * 100.0 / sysDiff);
                        }
                        lastIdleTime = currentIdle;
                        lastSystemTime = currentSystem;
                    }

                    if (gpuCategory != null)
                    {
                        try
                        {
                            List<string> instances = gpuCategory.GetInstanceNames()
                                .Where(x => x.Contains("pid_" + _targetPid + "_") && x.EndsWith("engtype_3D"))
                                .ToList();
                            float total = 0;
                            List<string> toRemove = gpuCounters.Keys.Except(instances).ToList();
                            foreach (string key in toRemove)
                            {
                                gpuCounters[key].Dispose();
                                gpuCounters.Remove(key);
                            }
                            foreach (string inst in instances)
                            {
                                if (!gpuCounters.ContainsKey(inst))
                                {
                                    PerformanceCounter pc = new PerformanceCounter("GPU Engine", "Utilization Percentage", inst, true);
                                    pc.NextValue();
                                    gpuCounters[inst] = pc;
                                }
                                else
                                {
                                    total += gpuCounters[inst].NextValue();
                                }
                            }
                            _currentGpu = total;
                        }
                        catch
                        {
                            _currentGpu = -1;
                        }
                    }
                    Thread.Sleep(1000);
                }
                catch
                {
                    StopOverlay();
                    break;
                }
            }
            foreach (PerformanceCounter pc in gpuCounters.Values) pc.Dispose();
            Log("Hardware Stats Monitor Thread Exited.");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FILETIME
        {
            public uint dwLowDateTime;
            public uint dwHighDateTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);
    }
}
