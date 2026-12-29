using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using WF = System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("GDTimer")]
[assembly: System.Reflection.AssemblyProduct("GDTimer")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]

namespace GDTimer
{
    public static class Lang
    {
        public static string Current = "en";

        private static readonly Dictionary<string, string[]> S = new Dictionary<string, string[]>
        {
            { "status_off", new[] { "Geometry Dash is not running", "Geometry Dash не запущена" } },
            { "status_menu", new[] { "In menu", "В меню" } },
            { "status_in", new[] { "in ", "в " } },
            { "status_in_fallback", new[] { "level", "уровне" } },
            { "status_paused", new[] { "Paused", "Пауза" } },
            { "today_none", new[] { "0 min", "0 мин" } },
            { "hero_today", new[] { "PLAYTIME TODAY", "ПЛЕЙТАЙМ ЗА СЕГОДНЯ" } },
            { "levels_today", new[] { "TODAY'S LEVELS", "УРОВНИ СЕГОДНЯ" } },
            { "hotkey_label", new[] { "Hotkey", "Горячая клавиша" } },
            { "autorun", new[] { "Start with Windows", "Запускать с Windows" } },
            { "quit", new[] { "Quit", "Выход" } },
            { "rec_hint", new[] { "Press a key · Esc cancels", "Нажмите клавишу · Esc — отмена" } },
            { "rec_busy", new[] { "Shortcut is taken", "Сочетание занято" } },
            { "tray_open", new[] { "Open", "Открыть" } },
            { "tray_exit", new[] { "Quit", "Выход" } },
            { "u_hour", new[] { "h", "ч" } },
            { "u_min", new[] { "min", "мин" } },
            { "u_sec", new[] { "s", "с" } },
            { "u_min_short", new[] { "m", "м" } },
            { "u_ltmin", new[] { "< 1 min", "< 1 мин" } },
        };

        private static readonly string[] MonthsEn =
            { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
        private static readonly string[] MonthsRu =
            { "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь", "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь" };
        private static readonly string[] MonthsGenEn =
            { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
        private static readonly string[] MonthsGenRu =
            { "января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа", "сентября", "октября", "ноября", "декабря" };
        private static readonly string[] WeekdaysEn = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };
        private static readonly string[] WeekdaysRu = { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };

        public static bool IsRu() { return Current == "ru"; }

        public static string T(string key)
        {
            string[] v;
            if (!S.TryGetValue(key, out v)) return key;
            return IsRu() ? v[1] : v[0];
        }

        public static string MonthName(int month) { return IsRu() ? MonthsRu[month - 1] : MonthsEn[month - 1]; }

        public static string DayTitle(DateTime date)
        {
            return IsRu()
                ? date.Day + " " + MonthsGenRu[date.Month - 1]
                : MonthsGenEn[date.Month - 1] + " " + date.Day;
        }

        public static string Weekday(int i) { return IsRu() ? WeekdaysRu[i] : WeekdaysEn[i]; }
    }

    public class App : Application
    {
        [STAThread]
        public static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "GDTimer_SingleInstance", out created))
            {
                if (!created) return;
                new App().Run();
            }
        }

        private Store store;
        private Tray tray;
        private MainWindow window;
        private GdMemory mem = new GdMemory();
        private string lastLevel;
        private int saveCounter;
        private DispatcherTimer timer;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            store = new Store();
            tray = new Tray();
            tray.Open += ShowWindow;
            tray.Exit += ExitApp;

            window = new MainWindow(store);
            window.QuitRequested += ExitApp;
            window.LanguageChanged += () => tray.ApplyLanguage();
            tray.ApplyLanguage();
            SessionEnding += (sn, ev) =>
            {
                try { window.SavePosition(); } catch { }
                try { store.Save(); } catch { }
            };

            timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += Tick;
            timer.Start();

            ShowWindow();
        }

        private void Tick(object sender, EventArgs e)
        {
            mem.Poll();
            var st = mem.State;
            if (st.Playing && !st.Paused)
            {
                store.AddSecond(DateTime.Today);
                if (!string.IsNullOrEmpty(st.LevelName))
                {
                    store.AddLevelSecond(DateTime.Today, st.LevelName);
                    lastLevel = st.LevelName;
                }
                if (++saveCounter % 10 == 0) store.Save();
            }
            window.ReportState(st, lastLevel);
        }

        private void ShowWindow()
        {
            window.Show();
            window.Activate();
        }

        private void ExitApp()
        {
            window.SavePosition();
            store.Save();
            try { tray.Dispose(); } catch { }
            Shutdown();
        }
    }

    public class Store
    {
        private readonly Dictionary<string, long> seconds = new Dictionary<string, long>();
        private readonly Dictionary<string, Dictionary<string, long>> levels = new Dictionary<string, Dictionary<string, long>>();

        private static string FilePath
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GDTimer", "daily.txt");
            }
        }

        private static string LevelsFile
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GDTimer", "levels.txt");
            }
        }

        public Store()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var p = line.Split(',');
                    if (p.Length != 2) continue;
                    DateTime date;
                    long val;
                    if (DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out date)
                        && long.TryParse(p[1], out val)
                        && date >= new DateTime(2020, 1, 1) && date <= DateTime.Today)
                        seconds[p[0]] = val;
                }
            }
            catch { }

            try
            {
                if (!File.Exists(LevelsFile)) return;
                foreach (var line in File.ReadAllLines(LevelsFile))
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    var p = line.Split('\t');
                    if (p.Length != 3) continue;
                    DateTime date;
                    long val;
                    if (DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out date)
                        && long.TryParse(p[1], out val) && val >= 0
                        && date >= new DateTime(2020, 1, 1) && date <= DateTime.Today)
                    {
                        var name = p[2];
                        if (string.IsNullOrEmpty(name)) continue;
                        Dictionary<string, long> day;
                        if (!levels.TryGetValue(p[0], out day))
                        {
                            day = new Dictionary<string, long>();
                            levels[p[0]] = day;
                        }
                        long cur;
                        day.TryGetValue(name, out cur);
                        day[name] = cur + val;
                    }
                }
            }
            catch { }
        }

        public void AddSecond(DateTime day)
        {
            var k = day.ToString("yyyy-MM-dd");
            long cur;
            seconds.TryGetValue(k, out cur);
            seconds[k] = cur + 1;
        }

        public void AddLevelSecond(DateTime day, string level)
        {
            if (string.IsNullOrEmpty(level)) return;
            level = level.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (level.Length == 0 || level.Length > 120) return;
            var k = day.ToString("yyyy-MM-dd");
            Dictionary<string, long> dayMap;
            if (!levels.TryGetValue(k, out dayMap))
            {
                dayMap = new Dictionary<string, long>();
                levels[k] = dayMap;
            }
            long cur;
            dayMap.TryGetValue(level, out cur);
            dayMap[level] = cur + 1;
        }

        public Dictionary<string, long> LevelsOn(DateTime day)
        {
            Dictionary<string, long> dayMap;
            if (levels.TryGetValue(day.ToString("yyyy-MM-dd"), out dayMap))
                return dayMap;
            return new Dictionary<string, long>();
        }

        public long Get(DateTime day)
        {
            long v;
            seconds.TryGetValue(day.ToString("yyyy-MM-dd"), out v);
            return v;
        }

        public long SecondsToday()
        {
            return Get(DateTime.Today);
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath,
                    seconds.Select(kvp => kvp.Key + "," + kvp.Value).ToArray());
            }
            catch { }

            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LevelsFile));
                var lines = new List<string>();
                foreach (var day in levels)
                    foreach (var lv in day.Value)
                        if (lv.Value > 0)
                            lines.Add(day.Key + "\t" + lv.Value + "\t" + lv.Key);
                File.WriteAllLines(LevelsFile, lines.ToArray());
            }
            catch { }
        }
    }

    public struct GameState
    {
        public bool Running;
        public bool Playing;
        public bool Paused;
        public string LevelName;
    }

    public class GdMemory
    {
        private const string ProcessName = "GeometryDash";
        private const int GameManagerSingletonRva = 0x6C2ED8;
        private const int PlayLayerOffset = 0x208;
        private const int PlayLayerPausedOffset = 0x39EF;
        private const int LevelNameOffset = 0x158;
        private const string GJGameLevelRtti = ".?AVGJGameLevel@@";

        private const int PROCESS_VM_READ = 0x0010;
        private const int PROCESS_QUERY_INFORMATION = 0x0400;

        private IntPtr handle = IntPtr.Zero;
        private int pid;
        private IntPtr moduleBase;
        private bool attached;
        private int levelOffset = -1;

        public GameState State { get; private set; }

        public void Poll()
        {
            var st = new GameState();
            try { PollCore(ref st); } catch { }
            State = st;
        }

        private void PollCore(ref GameState st)
        {
            if (!EnsureAttached()) return;
            st.Running = true;

            ulong gm = ReadU64(Add(moduleBase, GameManagerSingletonRva));
            if (gm == 0) return;

            ulong pl = ReadU64(Add((IntPtr)(long)gm, PlayLayerOffset));
            if (pl == 0) return;
            st.Playing = true;
            st.Paused = ReadU8(Add((IntPtr)(long)pl, PlayLayerPausedOffset)) != 0;

            if (levelOffset < 0)
                levelOffset = FindPointerOffset((IntPtr)(long)pl, 0x2000, GJGameLevelRtti);
            if (levelOffset >= 0)
            {
                ulong lvl = ReadU64(Add((IntPtr)(long)pl, levelOffset));
                if (lvl != 0) st.LevelName = ReadStdString(Add((IntPtr)(long)lvl, LevelNameOffset));
            }
        }

        private bool EnsureAttached()
        {
            if (attached)
            {
                try
                {
                    using (var p = Process.GetProcessById(pid))
                    {
                        if (!p.HasExited) return true;
                    }
                }
                catch { }
                Detach();
            }
            return Attach();
        }

        private bool Attach()
        {
            try
            {
                var procs = Process.GetProcessesByName(ProcessName);
                if (procs.Length == 0) return false;
                IntPtr b;
                int id;
                using (var p = procs[0])
                {
                    try { b = p.MainModule.BaseAddress; } catch { return false; }
                    id = p.Id;
                }
                foreach (var proc in procs) { try { proc.Dispose(); } catch { } }
                IntPtr h = OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, false, id);
                if (h == IntPtr.Zero) return false;
                pid = id;
                handle = h;
                moduleBase = b;
                attached = true;
                levelOffset = -1;
                return true;
            }
            catch { return false; }
        }

        private void Detach()
        {
            try { if (handle != IntPtr.Zero) CloseHandle(handle); } catch { }
            handle = IntPtr.Zero;
            attached = false;
        }

        private int FindPointerOffset(IntPtr obj, int size, string rtti)
        {
            for (int off = 0; off + 8 <= size; off += 8)
            {
                ulong p = ReadU64(Add(obj, off));
                if (p < 0x10000 || p > 0x7FFFFFFFFFFFUL) continue;
                ulong vtable = ReadU64((IntPtr)(long)p);
                if (vtable == 0) continue;
                var name = RttiName((IntPtr)(long)vtable);
                if (name == rtti) return off;
            }
            return -1;
        }

        private string RttiName(IntPtr vtable)
        {
            ulong colVal = ReadU64(Add(vtable, -8));
            if (colVal == 0) return null;
            IntPtr col = (IntPtr)(long)colVal;
            if (ReadU32(col) != 1) return null;
            uint tdRva = ReadU32(Add(col, 0xC));
            if (tdRva == 0) return null;
            return ReadCString(Add(Add(moduleBase, tdRva), 0x10), 64);
        }

        private string ReadStdString(IntPtr s)
        {
            var b = new byte[32];
            if (!ReadRaw(s, b, 32)) return null;
            ulong size = BitConverter.ToUInt64(b, 16);
            ulong cap = BitConverter.ToUInt64(b, 24);
            if (size == 0) return "";
            if (size > 512) size = 512;
            if (cap < 16 || cap > 4096)
                return Encoding.UTF8.GetString(b, 0, (int)size);
            ulong ptr = BitConverter.ToUInt64(b, 0);
            if (ptr == 0) return "";
            return ReadCString((IntPtr)(long)ptr, (int)size);
        }

        private string ReadCString(IntPtr addr, int max)
        {
            var b = new byte[max];
            if (!ReadRaw(addr, b, max)) return null;
            int n = 0;
            while (n < max && b[n] != 0) n++;
            return Encoding.UTF8.GetString(b, 0, n);
        }

        private ulong ReadU64(IntPtr addr)
        {
            var b = new byte[8];
            if (!ReadRaw(addr, b, 8)) return 0;
            return BitConverter.ToUInt64(b, 0);
        }

        private uint ReadU32(IntPtr addr)
        {
            var b = new byte[4];
            if (!ReadRaw(addr, b, 4)) return 0;
            return BitConverter.ToUInt32(b, 0);
        }

        private byte ReadU8(IntPtr addr)
        {
            var b = new byte[1];
            if (!ReadRaw(addr, b, 1)) return 0;
            return b[0];
        }

        private bool ReadRaw(IntPtr addr, byte[] buf, int size)
        {
            if (!attached || handle == IntPtr.Zero) return false;
            IntPtr read;
            return ReadProcessMemory(handle, addr, buf, size, out read) && read.ToInt64() == size;
        }

        private static IntPtr Add(IntPtr p, long off)
        {
            return new IntPtr(p.ToInt64() + off);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress,
            [Out] byte[] lpBuffer, int dwSize, out IntPtr lpNumberOfBytesRead);
    }

    public class Tray : IDisposable
    {
        private WF.NotifyIcon icon;
        private WF.ToolStripMenuItem menuOpen;
        private WF.ToolStripMenuItem menuExit;

        public event Action Open;
        public event Action Exit;

        public Tray()
        {
            icon = new WF.NotifyIcon { Text = "GDTimer", Visible = true };
            try
            {
                icon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                    System.Reflection.Assembly.GetExecutingAssembly().Location);
            }
            catch
            {
                icon.Icon = System.Drawing.SystemIcons.Application;
            }
            menuOpen = new WF.ToolStripMenuItem(Lang.T("tray_open"));
            menuOpen.Click += (s, e) => { if (Open != null) Open(); };
            menuExit = new WF.ToolStripMenuItem(Lang.T("tray_exit"));
            menuExit.Click += (s, e) => { if (Exit != null) Exit(); };
            var menu = new WF.ContextMenuStrip();
            menu.Items.Add(menuOpen);
            menu.Items.Add(menuExit);
            icon.ContextMenuStrip = menu;
            icon.MouseDoubleClick += (s, e) => { if (e.Button == WF.MouseButtons.Left && Open != null) Open(); };
        }

        public void ApplyLanguage()
        {
            if (menuOpen != null) menuOpen.Text = Lang.T("tray_open");
            if (menuExit != null) menuExit.Text = Lang.T("tray_exit");
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }

    public partial class MainWindow : Window
    {

        private const string BorderHex = "#243767", TextHex = "#e3e9ff", MutedHex = "#b5dfff",
            AccentHex = "#51ff86", ErrorHex = "#ff8989";
        private static Brush B(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        private static TextBlock Tabular(TextBlock tb)
        {
            Typography.SetNumeralAlignment(tb, FontNumeralAlignment.Tabular);
            return tb;
        }

        private readonly Store store;
        private DateTime viewMonth;
        private long lastRenderedMinute = -1;
        private string currentLevel;
        private string lastRenderedLevel;
        private bool recording;
        private int hkMods = 0;
        private int hkVk = 0x77;
        private HwndSource hwndSource;
        private DispatcherTimer hintTimer;

        private const int HOTKEY_ID = 0xB009;
        private const int WM_HOTKEY = 0x0312;
        private const int MOD_ALT = 0x1;
        private const int MOD_CONTROL = 0x2;
        private const int MOD_SHIFT = 0x4;
        private const int MOD_WIN = 0x8;
        private const int MOD_NOREPEAT = 0x4000;

        public event Action QuitRequested;

        public MainWindow(Store store)
        {
            this.store = store;
            viewMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            Title = "GDTimer";

            FontFamily = new FontFamily("Segoe UI");
            double scale = Math.Min(0.52, Math.Min((SystemParameters.WorkArea.Height-20)/1252, (SystemParameters.WorkArea.Width-20)/720));
            Width = 720 * scale;
            Height = 1252 * scale;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Transparent;

            Resources = (ResourceDictionary)XamlReader.Parse(StylesXaml);

            Content = BuildLayout();
            LoadSettings();
            ApplyLanguage();
            HotkeyMessage(FormatHotkey());

            MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            LoadPosition();

            Loaded += (s, e) =>
            {

                bool autorun = AutorunEnabled();
                SetSwitch(autorun);

                if (autorun) SetAutorun(true);
                RefreshAll();
                InstallHotkeyHook();
            };
            Closing += (s, e) => { e.Cancel = true; SavePosition(); Hide(); };
        }

        public void ReportState(GameState st, string lastLevel)
        {
            if (!string.IsNullOrEmpty(lastLevel)) currentLevel = lastLevel;

            if (!st.Running)
            {
                statusText.Text = L("Не запущена","GD offline");
            }
            else if (st.Playing && !st.Paused)
            {
                var nm = !string.IsNullOrEmpty(st.LevelName) ? st.LevelName : currentLevel;
                statusText.Text = Lang.T("status_in") + (string.IsNullOrEmpty(nm) ? Lang.T("status_in_fallback") : nm);
            }
            else if (st.Playing)
            {
                statusText.Text = Lang.T("status_paused");
            }
            else
            {
                statusText.Text = Lang.T("status_menu");
            }

            statusText.ToolTip=st.Running ? statusText.Text : Lang.T("status_off");
            if(today!=DateTime.Today) {
                today=DateTime.Today;
                if(!selection.HasValue) viewMonth=new DateTime(today.Year,today.Month,1);
                lastRenderedMinute=-1;
            }
            var secs = store.SecondsToday();

            var minute = secs == 0 ? -2 : secs / 60;
            if (minute != lastRenderedMinute || currentLevel != lastRenderedLevel)
            {
                lastRenderedMinute = minute;
                lastRenderedLevel = currentLevel;
                RefreshAll();
            } else UpdateSummary();
        }

        private static string FmtWords(long total)
        {
            var h = total / 3600;
            var m = (total % 3600) / 60;
            var s = total % 60;
            if (h > 0) return h + " " + Lang.T("u_hour") + " " + m.ToString("00") + " " + Lang.T("u_min");
            if (m > 0) return m + " " + Lang.T("u_min") + " " + s.ToString("00") + " " + Lang.T("u_sec");
            return s + " " + Lang.T("u_sec");
        }

        private static string FmtShort(long total)
        {
            var h = total / 3600;
            var m = (total % 3600) / 60;
            if (h > 0) return h + " " + Lang.T("u_hour") + " " + m.ToString("00") + " " + Lang.T("u_min_short");
            if (m > 0) return m + " " + Lang.T("u_min");
            return Lang.T("u_ltmin");
        }

        private void Go(int delta)
        {
            if (delta == 0)
                viewMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            else
            {
                var next = viewMonth.AddMonths(delta);
                if(next.Year < 2020 || next.Year > 9998) return;
                viewMonth = next;
            }
            RefreshAll();
        }

        public event Action LanguageChanged;

        public void SetLang(string code)
        {
            if (code != "en" && code != "ru") return;
            Lang.Current = code;
            SaveSettings();
            ApplyLanguage();
            if (LanguageChanged != null) LanguageChanged();
        }

        private void SetDayTooltip(Border border, DateTime date, long secs)
        {
            var list = new List<KeyValuePair<string, long>>();
            foreach (var kv in store.LevelsOn(date))
                if (kv.Value > 0) list.Add(kv);
            if (list.Count == 0 && secs <= 0) return;
            list.Sort((a, b) => b.Value.CompareTo(a.Value));

            var stack = new StackPanel { MinWidth = 190, MaxWidth = 300 };

            var head = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 7) };
            var dateTxt = new TextBlock
            {
                Text = Lang.DayTitle(date),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = B(TextHex),
                VerticalAlignment = VerticalAlignment.Center
            };
            var totTxt = Tabular(new TextBlock
            {
                Text = FmtWords(secs),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = B(AccentHex),
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(totTxt, Dock.Right);
            head.Children.Add(dateTxt);
            head.Children.Add(totTxt);
            stack.Children.Add(head);

            stack.Children.Add(new Border { Height = 1, Background = B(BorderHex), Margin = new Thickness(0, 0, 0, 6) });

            foreach (var kv in list)
            {
                var row = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 2, 0, 2) };
                var name = new TextBlock
                {
                    Text = kv.Key,
                    FontSize = 11.5,
                    Foreground = B(MutedHex),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var time = Tabular(new TextBlock
                {
                    Text = FmtShort(kv.Value),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = B(TextHex),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(16, 0, 0, 0)
                });
                DockPanel.SetDock(time, Dock.Right);
                row.Children.Add(name);
                row.Children.Add(time);
                stack.Children.Add(row);
            }

            border.ToolTip = new ToolTip { Content=stack, Background=B("#040e25"), BorderBrush=B("#304e79"), Padding=new Thickness(10) };
            ToolTipService.SetInitialShowDelay(border, 150);
            ToolTipService.SetShowDuration(border, 60000);
            ToolTipService.SetPlacement(border, PlacementMode.Mouse);
        }

        private static string PosFile
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GDTimer", "pos.txt");
            }
        }

        public void SavePosition()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PosFile));
                File.WriteAllText(PosFile, ((int)Left).ToString() + "," + ((int)Top).ToString());
            }
            catch { }
        }

        private void LoadPosition()
        {
            double left = double.NaN, top = double.NaN;
            try
            {
                if (File.Exists(PosFile))
                {
                    var p = File.ReadAllText(PosFile).Split(',');
                    int l, t;
                    if (p.Length == 2 && int.TryParse(p[0], out l) && int.TryParse(p[1], out t))
                    {
                        left = l;
                        top = t;
                    }
                }
            }
            catch { }

            var area = SystemParameters.WorkArea;
            if (double.IsNaN(left) || double.IsNaN(top)
                || left < 0 || top < 0
                || left + Width > area.Right + 10 || top + Height > area.Bottom + 10)
            {
                left = area.Right - Width - 12;
                top = area.Bottom - Height - 12;
            }
            Left = left;
            Top = top;
        }

        private static bool AutorunEnabled()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    return k != null && k.GetValue("GDTimer") != null;
            }
            catch { return false; }
        }

        private static void SetAutorun(bool enable)
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (enable)
                        k.SetValue("GDTimer", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\"");
                    else
                    {
                        try { k.DeleteValue("GDTimer", false); } catch { }
                    }
                }
            }
            catch { }
        }

        private void InstallHotkeyHook()
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            hwndSource = HwndSource.FromHwnd(hwnd);
            if (hwndSource != null) hwndSource.AddHook(WndProc);
            PreviewKeyDown += OnPreviewKeyDown;
            IsVisibleChanged += (s, e) => { if (!IsVisible && recording) StopRecording(); };
            if (!RegisterHotKey(hwnd, HOTKEY_ID, (uint)(hkMods | MOD_NOREPEAT), hkVk))
                ShowHint(Lang.T("rec_busy"));
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                // Windows delivers the current shortcut as WM_HOTKEY instead of PreviewKeyDown.
                if (recording) StopRecording();
                else ToggleVisible();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void ToggleVisible()
        {
            if (IsVisible) Hide();
            else
            {
                Show();
                Activate();
            }
        }

        private void StartRecording()
        {
            if (hintTimer != null) hintTimer.Stop();
            recording = true;
            HotkeyMessage(Lang.T("rec_hint"));
            hotkeyButton.Foreground = B(AccentHex);
        }

        private void StopRecording()
        {
            recording = false;
            hotkeyButton.Foreground = B(MutedHex);
            HotkeyMessage(FormatHotkey());
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!recording) return;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Escape)
            {
                e.Handled = true;
                StopRecording();
                return;
            }
            if (key == Key.LeftCtrl || key == Key.RightCtrl
                || key == Key.LeftAlt || key == Key.RightAlt
                || key == Key.LeftShift || key == Key.RightShift
                || key == Key.LWin || key == Key.RWin)
                return;

            var mods = Keyboard.Modifiers;
            e.Handled = true;

            int m = 0;
            if ((mods & ModifierKeys.Alt) != 0) m |= MOD_ALT;
            if ((mods & ModifierKeys.Control) != 0) m |= MOD_CONTROL;
            if ((mods & ModifierKeys.Shift) != 0) m |= MOD_SHIFT;
            if ((mods & ModifierKeys.Windows) != 0) m |= MOD_WIN;
            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk != 0) ApplyHotkey(m, vk);
        }

        private void ApplyHotkey(int mods, int vk)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            UnregisterHotKey(hwnd, HOTKEY_ID);
            if (RegisterHotKey(hwnd, HOTKEY_ID, (uint)(mods | MOD_NOREPEAT), vk))
            {
                hkMods = mods;
                hkVk = vk;
                SaveSettings();
                StopRecording();
            }
            else
            {
                RegisterHotKey(hwnd, HOTKEY_ID, (uint)(hkMods | MOD_NOREPEAT), hkVk);
                StopRecording();
                ShowHint(Lang.T("rec_busy"));
            }
        }

        private void ShowHint(string text)
        {
            HotkeyMessage(text);
            hotkeyButton.Foreground = B(ErrorHex);
            if (hintTimer == null)
            {
                hintTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
                hintTimer.Tick += (s, e) =>
                {
                    hintTimer.Stop();
                    if (recording) return;
                    HotkeyMessage(FormatHotkey());
                    hotkeyButton.Foreground = B(MutedHex);
                };
            }
            hintTimer.Stop();
            hintTimer.Start();
        }

        private string FormatHotkey()
        {
            var parts = new List<string>();
            if ((hkMods & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((hkMods & MOD_ALT) != 0) parts.Add("Alt");
            if ((hkMods & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((hkMods & MOD_WIN) != 0) parts.Add("Win");
            parts.Add(KeyName(hkVk));
            return string.Join(" + ", parts.ToArray());
        }

        private static string KeyName(int vk)
        {
            var n = KeyInterop.KeyFromVirtualKey(vk).ToString();
            if (n.Length == 2 && n[0] == 'D' && n[1] >= '0' && n[1] <= '9') return n[1].ToString();
            if (n.StartsWith("NumPad")) return "Num " + n.Substring(6);
            return n;
        }

        private static string SettingsFile
        {
            get
            {
                return System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GDTimer", "settings.txt");
            }
        }

        private void SaveSettings()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SettingsFile));
                File.WriteAllText(SettingsFile, "hotkey=" + hkMods + "," + hkVk + "\r\nlang=" + Lang.Current);
            }
            catch { }
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(SettingsFile)) return;
                foreach (var line in File.ReadAllLines(SettingsFile))
                {
                    if (line.StartsWith("hotkey="))
                    {
                        var p = line.Substring(7).Split(',');
                        int m, v;
                        if (p.Length == 2 && int.TryParse(p[0], out m) && int.TryParse(p[1], out v) && v > 0)
                        {
                            hkMods = m;
                            hkVk = v;
                        }
                    }
                    else if (line.StartsWith("lang="))
                    {
                        var code = line.Substring(5).Trim().ToLowerInvariant();
                        if (code == "ru" || code == "en") Lang.Current = code;
                    }
                }
            }
            catch { }
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, int vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const string StylesXaml = @"<ResourceDictionary
            xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
            xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
            <Style TargetType=""Button"">
                <Setter Property=""Background"" Value=""Transparent""/>
                <Setter Property=""Foreground"" Value=""#8B929E""/>
                <Setter Property=""FontSize"" Value=""10""/>
                <Setter Property=""Padding"" Value=""9,4""/>
                <Setter Property=""Cursor"" Value=""Hand""/>
                <Setter Property=""Template"">
                    <Setter.Value>
                        <ControlTemplate TargetType=""Button"">
                            <Border x:Name=""bd"" Background=""{TemplateBinding Background}"" CornerRadius=""7"" Padding=""{TemplateBinding Padding}"">
                                <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Margin=""0,1,0,0""/>
                            </Border>
                            <ControlTemplate.Triggers>
                                <Trigger Property=""IsMouseOver"" Value=""True"">
                                    <Setter TargetName=""bd"" Property=""Background"" Value=""#212eabff""/>
                                    <Setter TargetName=""bd"" Property=""TextElement.Foreground"" Value=""#F3FAF5""/>
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>

<ControlTemplate x:Key=""Rule"" TargetType=""Separator"">
        <Border Background=""#29416B"" Height=""1"" Margin=""9,4""/>
    </ControlTemplate>
    <Style x:Key=""Choice"" TargetType=""MenuItem"">
        <Setter Property=""Foreground"" Value=""#E3EBFF""/>
        <Setter Property=""Cursor"" Value=""Hand""/>
        <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""MenuItem"">
                    <Border x:Name=""Row"" Background=""Transparent"" BorderBrush=""Transparent""
                            BorderThickness=""1"" CornerRadius=""8"" Padding=""11,0,10,0"" MinHeight=""33"" Margin=""0,1"">
                        <DockPanel>
                            <Path x:Name=""Mark"" DockPanel.Dock=""Right"" VerticalAlignment=""Center""
                                  Margin=""15,0,0,0"" Visibility=""Hidden"" Data=""M 0 5 L 4 9 L 12 0""
                                  Stroke=""#57FF94"" StrokeThickness=""2"" StrokeLineJoin=""Round""
                                  StrokeStartLineCap=""Round"" StrokeEndLineCap=""Round"">
                                <Path.Effect><DropShadowEffect Color=""#00FF79"" BlurRadius=""7"" ShadowDepth=""0"" Opacity=""0.7""/></Path.Effect>
                            </Path>
                            <ContentPresenter ContentSource=""Header"" VerticalAlignment=""Center"" RecognizesAccessKey=""True""/>
                        </DockPanel>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsChecked"" Value=""True"">
                            <Setter Property=""Foreground"" Value=""#69FFA6""/>
                            <Setter Property=""FontWeight"" Value=""SemiBold""/>
                            <Setter TargetName=""Row"" Property=""Background"" Value=""#0A3032""/>
                            <Setter TargetName=""Row"" Property=""BorderBrush"" Value=""#156351""/>
                            <Setter TargetName=""Mark"" Property=""Visibility"" Value=""Visible""/>
                        </Trigger>
                        <Trigger Property=""IsHighlighted"" Value=""True"">
                            <Setter TargetName=""Row"" Property=""Background"" Value=""#103050""/>
                            <Setter TargetName=""Row"" Property=""BorderBrush"" Value=""#3488BC""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style x:Key=""Flyout"" TargetType=""ContextMenu"">
        <Setter Property=""FontFamily"" Value=""Segoe UI""/>
        <Setter Property=""FontSize"" Value=""13""/>
        <Setter Property=""HasDropShadow"" Value=""False""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ContextMenu"">
                    <Grid Margin=""7"" MinWidth=""153"">
                        <Border CornerRadius=""14"" Background=""#081531"">
                            <Border.Effect><DropShadowEffect Color=""#1688FF"" BlurRadius=""13"" ShadowDepth=""0"" Opacity=""0.52""/></Border.Effect>
                        </Border>
                        <Border CornerRadius=""14"" BorderThickness=""1"" Padding=""5"">
                            <Border.BorderBrush>
                                <LinearGradientBrush StartPoint=""0,0"" EndPoint=""1,1"">
                                    <GradientStop Color=""#44DFFF"" Offset=""0""/>
                                    <GradientStop Color=""#274D99"" Offset=""0.48""/>
                                    <GradientStop Color=""#945BFF"" Offset=""1""/>
                                </LinearGradientBrush>
                            </Border.BorderBrush>
                            <Border.Background>
                                <LinearGradientBrush StartPoint=""0,0"" EndPoint=""1,1"">
                                    <GradientStop Color=""#081A35"" Offset=""0""/>
                                    <GradientStop Color=""#030B20"" Offset=""0.6""/>
                                    <GradientStop Color=""#100F34"" Offset=""1""/>
                                </LinearGradientBrush>
                            </Border.Background>
                            <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Cycle""/>
                        </Border>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
    }
}
