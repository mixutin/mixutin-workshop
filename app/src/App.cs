using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MixutinWorkshop {
  public static class Program {
    const string Scheme = "mixutinworkshop"; static readonly Regex Link = new Regex(@"\A" + Scheme + @"://install/([a-z0-9][a-z0-9-]{0,63})/?\z", RegexOptions.IgnoreCase);
    static string Exe { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }
    static string LinkId(string[] a) { var m = a.Length == 1 ? Link.Match(a[0]) : null; return m != null && m.Success ? m.Groups[1].Value.ToLowerInvariant() : ""; }

    [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint flags);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    /// <summary>People run this from their Downloads folder, so nothing that happens to lie there may be loaded.</summary>
    [STAThread] public static void Main(string[] args) { SetDefaultDllDirectories(0x800); Environment.CurrentDirectory = Environment.SystemDirectory; Run(args); }

    [MethodImpl(MethodImplOptions.NoInlining)] static void Run(string[] args) {
      bool test = Environment.GetEnvironmentVariable("MIXUTIN_DATA") != null; string name = "MixutinWorkshop-" + Process.GetCurrentProcess().SessionId + "-" + WindowsIdentity.GetCurrent().User.Value + (test ? "-test-" + (uint)Environment.GetEnvironmentVariable("MIXUTIN_DATA").GetHashCode() : ""); bool first; Mutex one;
      try { one = new Mutex(true, name, out first); } catch (UnauthorizedAccessException) { MessageBox.Show("The " + AppInfo.Name + " app is already open as administrator. Close it first, then try again.", AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Information); return; }
      using (one) {
        if (!first && args.Contains("--updated")) try { first = one.WaitOne(10000); } catch (AbandonedMutexException) { first = true; } // the old version is still closing
        if (!first) { try { using (var p = new NamedPipeClientStream(".", name, PipeDirection.Out, PipeOptions.None, TokenImpersonationLevel.Anonymous)) { p.Connect(3000); AllowSetForegroundWindow(-1); using (var w = new StreamWriter(p)) w.WriteLine(LinkId(args)); } } catch (Exception e) when (e is IOException || e is TimeoutException || e is UnauthorizedAccessException) { } return; }
        var app = new Application(); app.DispatcherUnhandledException += (s, e) => { e.Handled = true; MessageBox.Show("Something went wrong: " + e.Exception.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error); };
        if (test && args.Contains("--shot")) Space.Moving = false; Ui ui; try { ui = new Ui(new Manager(), Exe); } catch (Exception e) when (e is Problem || e is IOException || e is UnauthorizedAccessException) { MessageBox.Show(e.Message, AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error); return; }
        string link = test ? Environment.GetEnvironmentVariable("MIXUTIN_LINK") : Scheme; if (link != null) Register(link); try { File.Delete(Exe + ".old"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        new Thread(() => Listen(name, id => app.Dispatcher.BeginInvoke(new Action(() => ui.Open(id))))) { IsBackground = true }.Start();
        ui.Window.Loaded += async (s, e) => { await ui.Start(LinkId(args)); int i = Array.IndexOf(args, "--shot"), v = Array.IndexOf(args, "--view"); if (test && v >= 0) ui.See(args[v + 1]); if (test && i >= 0) { if (args.Length > i + 3 && args[i + 2] != "--view") { ui.Window.Height = int.Parse(args[i + 2]); ui.Window.Width = int.Parse(args[i + 3]); } await Task.Delay(1500); int d = Array.IndexOf(args, "--down"); ui.Scroll(d < 0 ? 0 : int.Parse(args[d + 1])); await Task.Delay(400); ui.Shot(args[i + 1]); app.Shutdown(); } };
        app.Run(ui.Window);
      }
    }
    /// <summary>Lets the Install buttons on the site open this app.</summary>
    static void Register(string scheme) { try { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + scheme)) { string c = "\"" + Exe + "\" \"%1\""; k.SetValue("", "URL:" + AppInfo.Name); k.SetValue("URL Protocol", ""); using (var o = k.CreateSubKey(@"shell\open\command")) if (o.GetValue("") as string != c) o.SetValue("", c); } } catch (Exception e) when (e is UnauthorizedAccessException || e is System.Security.SecurityException || e is IOException) { } }
    /// <summary>Takes links from a second start of the app. Only programs of the same Windows user can connect.</summary>
    static void Listen(string name, Action<string> got) {
      var only = new PipeSecurity(); only.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
      while (true) try { using (var p = new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 256, 256, only)) { p.WaitForConnection(); var b = new byte[100]; var read = p.ReadAsync(b, 0, b.Length); if (!read.Wait(3000)) continue; string id = Encoding.ASCII.GetString(b, 0, read.Result).Trim(); got(Rules.Id.IsMatch(id) ? id : ""); } }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is AggregateException || e is ObjectDisposedException) { Thread.Sleep(500); }
    }
  }

  public partial class Ui {
    public readonly Window Window; readonly Manager m; readonly string exe; readonly Panel page, games, tabs; readonly UIElement back; string view = "home", mod, find = ""; readonly Button update; readonly Border banner; readonly TextBlock bannerText; readonly ProgressBar bar;
    string game, arrived; bool busy; Action<Key> capture; bool loaded; string pending = "", drawn = "", asked = ""; bool asking, due; Spot spot;
    T Named<T>(string n) where T : class { return (T)Window.FindName(n); } object Res(string k) { return Window.FindResource(k); }

    public Ui(Manager manager, string exePath) {
      m = manager; exe = exePath; if (m.State.options.motion != null) Space.Moving &= m.State.options.motion.Value; string look; using (var s = new StreamReader(typeof(Ui).Assembly.GetManifestResourceStream("Main.xaml"))) look = s.ReadToEnd().Replace("{APPFONT}", System.Security.SecurityElement.Escape(Space.Font(m.Data))); Window = (Window)XamlReader.Parse(Space.Moving ? look : look.Replace("0:0:0.18", "0:0:0")); using (var s = typeof(Ui).Assembly.GetManifestResourceStream("app.ico")) Window.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
      Space.Attach(Window); back = Space.Back(Window, Named<ScrollViewer>("Scroll")); Space.Choose(Named<Border>("Back"), back, m.State.options.hole); RenderCapability.TierChanged += (s, e) => Space.Choose(Named<Border>("Back"), back, m.State.options.hole); /* over Remote Desktop, for example */
      using (var s = typeof(Ui).Assembly.GetManifestResourceStream("app.ico")) Named<Border>("Logo").Child = Call(AppInfo.Name + " logo", new Image { Source = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderByDescending(f => f.PixelWidth).First() }); if (!Space.Live) Named<Border>("Hole").Child = Space.Hole(236);
      Named<Button>("Small").Click += (s, e) => Window.WindowState = WindowState.Minimized; Named<Button>("Large").Click += (s, e) => Window.WindowState = Window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; Named<Button>("Shut").Click += (s, e) => Window.Close();
      Window.StateChanged += (s, e) => { bool full = Window.WindowState == WindowState.Maximized; Named<Grid>("Root").Margin = new Thickness(full ? 7 : 0); var b = Named<Button>("Large"); b.Content = full ? "\uE923" : "\uE922"; AutomationProperties.SetName(b, full ? "Restore" : "Maximize"); };
      Window.Title = Named<TextBlock>("Brand").Text = AppInfo.Name; Named<Button>("Site").Content = "Open " + Manager.Site; page = Named<Panel>("Page"); games = Named<Panel>("Games"); tabs = Named<Panel>("Tabs"); update = Named<Button>("UpdateApp"); banner = Named<Border>("Banner"); bannerText = Named<TextBlock>("BannerText"); bar = Named<ProgressBar>("Progress"); AutomationProperties.SetName(bar, "Download progress"); AutomationProperties.SetLiveSetting(bannerText, AutomationLiveSetting.Assertive);
      Named<TextBlock>("AppVersion").Text = "Version " + Manager.AppVersion; Named<Button>("BannerClose").Click += (s, e) => banner.Visibility = Visibility.Collapsed; Named<Button>("Site").Click += (s, e) => Web("https://" + Manager.Site + "/");
      update.Click += async (s, e) => await Do(async () => { await m.UpdateApp(exe, Report()); Process.Start(exe, "--updated"); Application.Current.Shutdown(); });
      Window.PreviewKeyDown += (s, e) => { if (capture == null) return; e.Handled = true; var c = capture; capture = null; c(e.Key == Key.System ? e.SystemKey : e.Key); };
      Window.Height = Math.Min(Window.Height, SystemParameters.WorkArea.Height); Window.Width = Math.Min(Window.Width, SystemParameters.WorkArea.Width); Window.MinHeight = Math.Min(Window.MinHeight, Window.Height); Window.MinWidth = Math.Min(Window.MinWidth, Window.Width);
      // Redraws only when the game or its files changed meanwhile, and after the click that brought the window forward has landed.
      Action whenBack = async () => {
        if (Mouse.LeftButton == MouseButtonState.Pressed) { due = true; return; } if (!loaded || busy || capture != null || Keyboard.FocusedElement is TextBox) return; if (Look() != drawn) Show(); if (DateTime.UtcNow - m.Checked > TimeSpan.FromMinutes(m.Offline ? 1 : 30)) await Refresh(); };
      Window.Activated += (s, e) => Window.Dispatcher.BeginInvoke(whenBack, DispatcherPriority.Background); Window.PreviewMouseLeftButtonUp += (s, e) => { if (due) { due = false; Window.Dispatcher.BeginInvoke(whenBack, DispatcherPriority.Background); } };
      Window.Closing += (s, e) => { if (busy && !m.Downloading) { e.Cancel = true; Say("Wait for this to finish before closing.", false); } else if (Keyboard.FocusedElement is TextBox) Keyboard.ClearFocus(); };
    }
    static UIElement Call(string name, UIElement x) { AutomationProperties.SetName(x, name); return x; }
    static void Web(string url) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
    IProgress<double> Report() { return new Progress<double>(p => { bar.IsIndeterminate = false; bar.Value = p; }); }
    void Say(string text, bool bad) { bannerText.Text = text; banner.Background = new SolidColorBrush(bad ? Color.FromRgb(0x5A, 0x1C, 0x2A) : Color.FromRgb(0x14, 0x46, 0x3A)); banner.Visibility = Visibility.Visible; Space.Arrive(banner, 0); Announce(bannerText); }
    static void Announce(UIElement x) { var p = UIElementAutomationPeer.FromElement(x) ?? UIElementAutomationPeer.CreatePeerForElement(x); if (p != null) p.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged); }

    /// <summary>Runs one job at a time and shows how it went.</summary>
    async Task<bool> Do(Func<Task> job, string done = null) {
      if (busy) return false; busy = Space.Working = true; bool ok = false; spot = Where() ?? spot; banner.Visibility = Visibility.Collapsed; page.IsEnabled = tabs.IsEnabled = games.IsEnabled = update.IsEnabled = false; bar.IsIndeterminate = true; bar.Visibility = Visibility.Visible;
      try { await job(); ok = true; if (done != null) Say(done, false); } catch (Problem e) { Say(e.Message, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception) { Say("That didn't work: " + e.Message, true); }
      finally { busy = Space.Working = false; if (ok && done != null) Space.Flare(); page.IsEnabled = tabs.IsEnabled = games.IsEnabled = update.IsEnabled = true; bar.Visibility = Visibility.Collapsed; Show(); }
      if (pending != "") { string id = pending; pending = ""; var _ = Window.Dispatcher.BeginInvoke(new Action(() => Open(id))); } return ok;
    }
    public async Task Start(string link) {
      List<string> said = null; m.LoadSaved(); Show(); await Do(async () => { said = await Task.Run(() => m.Recover()); }); loaded = m.Catalog != null; Show(); if (said != null && said.Count > 0) Say(string.Join(" ", said), false);
      await Refresh(); if (link != "") Open(link);
    }
    /// <summary>Gets the newest list without blocking anything that's already on screen.</summary>
    async Task Refresh() { try { await m.LoadCatalog(); } catch (Problem e) { Say(e.Message, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("The mod list couldn't be saved: " + e.Message, true); } finally { loaded = true; } Quiet(); await Covers(); }
    async Task Covers() { if (await m.GetCovers()) Quiet(); }
    /// <summary>Gets the list because someone asked for it.</summary>
    async Task<bool> Reload() { bool ok = await Do(() => m.LoadCatalog()); if (ok) { var _ = Covers(); } return ok; }
    /// <summary>Draws again unless that would get in the way of typing.</summary>
    void Quiet() { if (Mouse.LeftButton == MouseButtonState.Pressed) { drawn = ""; due = true; return; } if (!busy && capture == null && !(Keyboard.FocusedElement is TextBox)) Show(); }

    /// <summary>Comes to the front, and offers to install a mod when an Install button on the site was pressed.</summary>
    public async void Open(string id) {
      if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal; Window.Activate(); if (id == "") return; if (busy || asking) { if (id != asked) pending = id; return; }
      if (Entry(id) == null || m.Offline || DateTime.UtcNow - m.Checked > TimeSpan.FromSeconds(10)) await Refresh(); if (busy || asking) { if (id != asked) pending = id; return; } var e = Entry(id); if (e == null) { Say(m.Catalog == null || m.Offline ? "Can't reach the mod site right now. Check your internet connection, then press Install again." : "That mod isn't on the site any more.", true); return; }
      Go("mod", null, id); var have = m.Get(id); if (have != null && have.on && !Rules.Newer(e.version, have.manifest.version)) { Say(e.manifest.name + " is already installed.", false); return; }
      if (StepsFirst(e.manifest)) { Say("Follow the steps on this page to set up " + e.manifest.name + ".", false); return; }
      if (m.GameDir(e.manifest.game) == null) { Say("Choose where " + e.manifest.game.Called() + " is installed, then press Install.", true); return; }
      bool yes; asked = id; try { yes = Ask((have != null && have.on ? "Update " : "Install ") + e.manifest.name + " for " + e.manifest.game.Called() + "?", have != null && have.on ? "Update" : "Install"); } finally { asked = ""; }
      if (yes) await Install(e);
    }

    /// <summary>Asks before doing something. Escape and closing the window mean no.</summary>
    bool Ask(string text, string yes) {
      var w = new Window { Title = AppInfo.Name, Owner = Window, Icon = Window.Icon, WindowStartupLocation = WindowStartupLocation.CenterOwner, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Background = (Brush)Res("Deep"), Foreground = (Brush)Res("Ink"), FontFamily = Window.FontFamily, FontSize = 15, UseLayoutRounding = true }; Space.Dark(w);
      var all = new StackPanel { Margin = new Thickness(28, 24, 28, 24), Width = 400 }; all.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }); var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) }; all.Children.Add(row);
      var no = new Button { Content = "Cancel", Style = (Style)Res("Plain"), IsCancel = true, Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(20, 9, 20, 9) }; var ok = new Button { Content = yes, Style = (Style)Res("Main"), IsDefault = true, MinWidth = 100 }; ok.Click += (s, e) => w.DialogResult = true; row.Children.Add(no); row.Children.Add(ok);
      AutomationProperties.SetHelpText(ok, text); w.Content = all; w.Loaded += (s, e) => ok.Focus(); Space.Arrive(all, 0); return Hold(() => w.ShowDialog() == true);
    }
    /// <summary>While a question is open, links from the site wait for their turn.</summary>
    bool Hold(Func<bool> show) { asking = true; try { return show(); } finally { asking = false; Window.Dispatcher.BeginInvoke(new Action(() => { if (!busy && !asking && pending != "") { string id = pending; pending = ""; Open(id); } }), DispatcherPriority.Background); } }

    // ---- keeping the keyboard's place when the page is drawn again ----
    class Spot { public Panel panel; public string name; public int index; }
    static IEnumerable<Control> Controls(DependencyObject x) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(x); i++) { var c = VisualTreeHelper.GetChild(x, i); var k = c as Control; if (k != null && k.Focusable && (k is ButtonBase || k is TextBox)) yield return k; else foreach (var y in Controls(c)) yield return y; } }
    static string NameOf(Control c) { string n = AutomationProperties.GetName(c); return n != "" ? n : (c is ContentControl ? ((ContentControl)c).Content as string : null) ?? ""; }
    Spot Where() { var f = Keyboard.FocusedElement as Control; if (f == null) return null; foreach (var p in new[] { tabs, games, page }) { var l = Controls(p).ToList(); int i = l.IndexOf(f); if (i >= 0) return new Spot { panel = p, name = NameOf(f), index = i }; } return null; }
    /// <summary>On the same page the keyboard stays where it was. On a new page it goes to the menu, never to a button that happens to be in the same place.</summary>
    void Back(Spot s, bool same) { if (s == null || !Window.IsActive || page.IsEnabled == false) return; Window.UpdateLayout(); if (!same && s.panel == page) { var nav = Controls(tabs).Concat(Controls(games)).ToList(); var here = nav.OfType<RadioButton>().FirstOrDefault(x => x.IsChecked == true) ?? nav.FirstOrDefault(); if (here != null) here.Focus(); return; }
      var l = Controls(s.panel).ToList(); if (l.Count == 0) return; var c = l.FirstOrDefault(x => NameOf(x) == s.name) ?? l[Math.Min(s.index, l.Count - 1)]; if (NameOf(c) != s.name && (c is TextBox || NameOf(c).StartsWith("Remove "))) c = l[0]; c.Focus(); }
    /// <summary>What the page depends on outside this app: where the games are and when their settings changed.</summary>
    string Look() { var l = All().Select(x => { var i = m.Get(x.id); string f = i == null || i.manifest.settings == null ? null : m.SettingsFile(i); var e = Entry(x.id); return x.id + "|" + (e == null ? "" : e.version) + "|" + m.GameDir(x.game) + "|" + (i == null ? m.FoundByHand(x).ToString() : i.on + " " + i.manifest.version + " " + i.variant) + "|" + (f == null ? "" : File.GetLastWriteTimeUtc(f).Ticks.ToString()) + (Guided(x) ? "|" + m.Lacks(x) + m.SavesCopied(x.game) : ""); }); return m.Offline + "" + m.AppUpdate + string.Join("\n", l); }
    ModEntry Entry(string id) { return m.Catalog == null ? null : m.Catalog.mods.FirstOrDefault(x => x.manifest.id == id); }
    static string GameKey(Manifest x) { return Manager.Key(x.game); }
    /// <summary>What's on the site, plus installed mods that aren't there any more.</summary>
    List<Manifest> All() { var l = m.Catalog == null ? new List<Manifest>() : m.Catalog.mods.Select(x => x.manifest).ToList(); l.AddRange(m.State.installs.Select(i => i.manifest).Where(x => l.All(y => y.id != x.id))); return l; }

    async Task Install(ModEntry e) {
      string id = e.manifest.id; var have = m.Get(id); if (view != "mod" || mod != id) { view = "mod"; mod = id; Named<ScrollViewer>("Scroll").ScrollToTop(); } if (Guided(e.manifest) && m.Lacks(e.manifest)) { Show(); Say("There's something to get first. The steps are on this page.", false); return; }
      bool ok = await Foreign(id, force => m.Add(e, force, Report()), e.manifest.name + (have != null ? " is updated to " + e.version + "." : HasSetup(e.manifest) ? " is installed. Now make it yours." : " is installed. Press Play to start the game.")); if (ok && have == null && HasSetup(e.manifest) && view == "mod" && mod == id) { at = 0; Go("setup", null, id); }
    }
    async Task<bool> Foreign(string mod, Func<bool, Task> job, string done) {
      m.Copied = false; bool ok = await Do(async () => { try { await job(false); } catch (ForeignFiles f) { if (!Ask(f.Message + "\n\nReplace it? The original is kept and put back when you turn this mod off.", "Replace")) throw new Problem("Nothing was changed."); await job(true); } }, done);
      if (ok && m.Copied) Say(done + m.CopyNote(mod, "what was there before"), false); return ok;
    }

    // ---- drawing ----
    TextBlock Text(string t, string style, Thickness margin = default(Thickness)) { return new TextBlock { Text = t, Style = (Style)Res(style), Margin = margin }; }
    Button Btn(string t, string style, Func<Task> click, string name = null, string icon = null) {
      var b = new Button { Content = t, Style = (Style)Res(style) }; if (name != null || icon != null) AutomationProperties.SetName(b, name ?? t);
      if (icon != null) { var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new TextBlock { Text = icon, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center }); row.Children.Add(new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center }); b.Content = row; }
      b.Click += async (s, e) => await click(); return b; }
    static BitmapImage Picture(string file, int width) { if (file == null) return null; try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = width; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); return b; } catch (Exception e) when (e is IOException || e is NotSupportedException || e is UriFormatException || e is FormatException) { return null; } }

    void Show() {
      var place = Where() ?? spot; if (!busy) spot = null; string before = arrived; Draw(); drawn = Look(); if (!busy) Back(place, arrived == before);
    }
    void Draw() {
      var all = All(); var keys = all.GroupBy(GameKey).ToList(); if (game == null || keys.All(k => k.Key != game)) game = keys.Select(k => k.Key).FirstOrDefault();
      update.Visibility = m.AppUpdate ? Visibility.Visible : Visibility.Collapsed; if (m.AppUpdate) update.Content = "Update app to " + m.Catalog.app.version;
      if (view == "game" && game == null || view == "mod" && all.All(x => x.id != mod)) view = "home"; if (view == "setup" && (m.Get(mod) == null || !HasSetup(m.Get(mod).manifest))) view = m.Get(mod) == null ? "home" : "mod"; stepsOpen = false; copyMoved = null; Space.Stage(view == "home");
      tabs.Children.Clear(); foreach (var x in new[] { "home,Home,\uE80F", "browse,Browse,\uE774", "mine,My mods,\uE8F1", "settings,Settings,\uE713" }) { var a = x.Split(','); var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 0, 2) }; line.Children.Add(Icon(a[2], 17, new Thickness(0, 0, 13, 0))); line.Children.Add(new TextBlock { Text = a[1], FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }); if (a[0] == "mine" && Updates().Count > 0) line.Children.Add(new Border { Background = (Brush)Res("Fire"), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(10, 0, 0, 0), Child = new TextBlock { Text = Updates().Count.ToString(), Foreground = (Brush)Res("Burnt"), FontSize = 12, FontWeight = FontWeights.SemiBold } }); Nav(tabs, line, a[1], view == a[0], () => Go(a[0])); }
      games.Children.Clear(); if (keys.Count > 0) games.Children.Add(Text("Games", "Note", new Thickness(14, 0, 0, 8)));
      foreach (var g in keys) {
        var x = g.First().game; int on = g.Count(y => { var i = m.Get(y.id); return i != null && i.on; }); bool here = m.GameDir(x) != null;
        var t = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Width = 150 }; t.Children.Add(new TextBlock { Text = x.Called(), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold }); t.Children.Add(new TextBlock { Text = !here ? x.copy != null ? "Not set up yet" : "Not found" : on == 0 ? "No mods on" : on == 1 ? "1 mod on" : on + " mods on", FontSize = 12, Foreground = (Brush)Res("Soft"), Margin = new Thickness(0, 3, 0, 0) });
        var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new Border { Width = 40, Height = 60, CornerRadius = new CornerRadius(5), Background = Fill(Picture(m.Art(x, "tall"), 80)) }); row.Children.Add(t); string key = g.Key; Nav(games, row, x.Called(), view == "game" && key == game, () => Go("game", key));
      }
      Space.Unglow(); page.Children.Clear(); if (all.Count == 0 && view != "settings") { Empty(); return; }
      string now = view + "/" + (view == "game" ? game : view == "mod" ? mod : view == "setup" ? mod + at : ""); bool fresh = arrived != now; arrived = now; body = new StackPanel { Margin = new Thickness(28, 6, 28, 30), HorizontalAlignment = HorizontalAlignment.Left }; page.SizeChanged -= Fit; page.SizeChanged += Fit; body.Tag = "body"; body.Width = Width(page.ActualWidth);
      if (view == "home") Home(keys.Select(k => k.ToList()).ToList()); else if (view == "browse") Browse(); else if (view == "mine") Mine(); else if (view == "settings") Preferences(keys.Select(k => k.First().game).ToList()); else if (view == "game") { Header(keys.First(k => k.Key == game).First().game); foreach (var x in keys.First(k => k.Key == game)) body.Children.Add(Row(x)); } else if (view == "setup") SetupPage(m.Get(mod).manifest); else { var x = all.First(y => y.id == mod); Detail(x); body.Children.Add(Card(x)); if (StepsFirst(x)) Steps(Entry(mod), x); }
      if (m.Offline && view != "settings") { var o = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) }; o.Children.Add(Text("The mod site can't be reached, so this list may be old.", "Note", new Thickness(0, 2, 12, 0))); o.Children.Add(Btn("Try again", "Link", () => Reload())); body.Children.Insert(0, o); }
      page.Children.Add(body); if (fresh) { int n = 0; foreach (UIElement x in page.Children) if (x != body) Space.Arrive(x, n++); foreach (UIElement x in body.Children) Space.Arrive(x, Math.Min(n++, 8)); }
    }
    StackPanel body;
    void Nav(Panel into, UIElement inside, string name, bool here, Action go) { var b = new RadioButton { Content = inside, Style = (Style)Res("GameItem"), IsChecked = here, GroupName = "nav" }; AutomationProperties.SetName(b, name); b.Checked += (s, e) => go(); into.Children.Add(b); }
    void Go(string to, string key = null, string id = null) { view = to; if (key != null) game = key; if (id != null) mod = id; Show(); Named<ScrollViewer>("Scroll").ScrollToTop(); }
    TextBlock Icon(string glyph, double size, Thickness margin) { return new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = size, FontWeight = FontWeights.Normal, Margin = margin, VerticalAlignment = VerticalAlignment.Center }; }
    Brush Fill(ImageSource p) { return p == null ? (Brush)Res("Deep") : new ImageBrush(p) { Stretch = Stretch.UniformToFill }; }
    ImageSource CoverOf(Manifest x, int width) { return Picture(m.Cover(Entry(x.id)), width) ?? Picture(m.Art(x.game, "hero"), width); }
    List<ModEntry> Updates() { return m.Catalog == null ? new List<ModEntry>() : m.Catalog.mods.Where(e => { var i = m.Get(e.manifest.id); return i != null && Rules.Newer(e.version, i.manifest.version); }).ToList(); }
    void Title(string t, string note) { var h = new StackPanel { Margin = new Thickness(28, 10, 28, 18) }; h.Children.Add(Text(t, "H1")); if (note != null) h.Children.Add(new TextBlock { Text = note, FontSize = 16, Foreground = (Brush)Res("Soft"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }); page.Children.Add(h); }
    void Section(string t) { body.Children.Add(Text(t, "H2", new Thickness(0, body.Children.Count == 0 ? 0 : 26, 0, 14))); }
    static string Count(int n, string what) { return n + " " + what + (n == 1 ? "" : "s"); }

    // ---- pages ----
    void Home(List<List<Manifest>> all) {
      Func<List<Manifest>, int> onIn = g => g.Count(x => { var i = m.Get(x.id); return i != null && i.on; }); bool any = m.State.installs.Count > 0; var ready = all.Where(g => m.GameDir(g[0].game) != null && g.Any(x => { var i = m.Get(x.id); return i != null && i.on; })).ToList(); var next = ready.FirstOrDefault(g => GameKey(g[0]) == m.State.options.last) ?? ready.FirstOrDefault() ?? all.FirstOrDefault(g => m.GameDir(g[0].game) != null && g.Any(x => m.Get(x.id) != null)); int on = next == null ? 0 : onIn(next);
      var h = new StackPanel { Margin = new Thickness(28, 0, 28, 0), MinHeight = 330, HorizontalAlignment = HorizontalAlignment.Left, Width = 310 }; page.Children.Add(h); var big = Text(next == null ? any ? "Where's your game?" : "Pick your first mod" : on == 0 ? "Your mods are off" : "Ready to play?", "H1", new Thickness(0, 62, 0, 0)); big.FontSize = 46; big.LineHeight = 48; big.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; h.Children.Add(big);
      h.Children.Add(new TextBlock { Text = next == null ? any ? "Its folder can't be found. Connect its drive, or choose the folder in Settings." : "Choose one, press Install, and it's in your game." : next[0].game.Called() + "\n" + (on == 0 ? "Plays the way it came" : Count(on, "mod") + " on"), FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 22) });
      var row = new WrapPanel(); h.Children.Add(row); var a = next == null && any ? Btn("Open settings", "Main", () => { Go("settings"); return Task.FromResult(0); }, null, "\uE713") : next == null ? Btn("Browse mods", "Main", () => { Go("browse"); return Task.FromResult(0); }, null, "\uE774") : PlayButton(next[0].game); a.Margin = new Thickness(0, 0, 12, 8); row.Children.Add(a); if (next != null) { string key = GameKey(next[0]); var b = Btn("Its mods", "Ghost", () => { Go("game", key); return Task.FromResult(0); }, null, "\uE8F1"); b.Margin = new Thickness(0, 0, 0, 8); row.Children.Add(b); }
      var up = Updates(); if (up.Count > 0) { Section("Updates"); foreach (var e in up) body.Children.Add(Row(e.manifest)); }
      if (m.Catalog != null && m.Catalog.mods.Count > 0) { Section("New mods"); var w = new WrapPanel { Margin = new Thickness(0, 0, -18, 0) }; foreach (var e in m.Catalog.mods.OrderByDescending(e => e.released, StringComparer.Ordinal).Take(3)) w.Children.Add(Tile(e.manifest)); body.Children.Add(w); }
      Section("Games"); var games = new WrapPanel(); body.Children.Add(games);
      foreach (var g in all) { var x = g[0].game; string key = GameKey(g[0]); var art = new Border { Width = 150, Height = 225, CornerRadius = new CornerRadius(12), Background = Fill(Picture(m.Art(x, "tall"), 300)) }; if (!(art.Background is ImageBrush)) art.Child = new TextBlock { Text = x.Called(), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold, FontSize = 16, Foreground = (Brush)Res("Ink"), Margin = new Thickness(12), VerticalAlignment = VerticalAlignment.Center }; var b = Btn("", "Link", () => { Go("game", key); return Task.FromResult(0); }, "Open " + x.Called()); b.Content = art; b.Margin = new Thickness(0, 0, 16, 16); Space.Lift(b); games.Children.Add(b); }
      body.Children.Add(Text("Made by " + AppInfo.Name + ". The app and our mods are free and open source.", "Note", new Thickness(0, 12, 0, 0)));
    }
    void Browse() {
      Title("Browse", "Every mod we've made. New ones show up here by themselves.");
      var box = new TextBox { Text = find, Width = 300, Padding = new Thickness(38, 10, 10, 10) }; AutomationProperties.SetName(box, "Search mods"); var hint = new TextBlock { Text = "Search mods or games", Foreground = (Brush)Res("Soft"), Margin = new Thickness(41, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false }; var glass = Icon("\uE721", 15, new Thickness(14, 0, 0, 0)); glass.IsHitTestVisible = false; var g = new Grid(); g.Children.Add(box); g.Children.Add(hint); g.Children.Add(glass); body.Children.Add(new Border { Child = g, BorderBrush = (Brush)Res("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Background = (Brush)Res("Deep"), Padding = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 22) });
      var list = new WrapPanel { Margin = new Thickness(0, 0, -18, 0) }; body.Children.Add(list); var none = Text("Nothing matches that. Try the name of a game.", "Note"); body.Children.Add(none);
      Action fill = () => { find = box.Text; hint.Visibility = find == "" ? Visibility.Visible : Visibility.Collapsed; Space.Unglow(); list.Children.Clear(); foreach (var x in (m.Catalog == null ? new List<ModEntry>() : m.Catalog.mods).Select(e => e.manifest).Where(x => find.Trim().Split(' ').All(w => (x.name + " " + x.game.name + " " + x.game.Called() + " " + x.summary).IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))) list.Children.Add(Tile(x)); none.Visibility = list.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }; fill(); box.TextChanged += (s, e) => fill();
    }
    void Mine() {
      int on = m.State.installs.Count(i => i.on); Title("My mods", m.State.installs.Count == 0 ? null : m.State.installs.Count + " installed, " + on + " on."); var up = Updates();
      if (m.State.installs.Count == 0) { body.Children.Add(Text("You haven't installed any mods yet.", "Note", new Thickness(0, 0, 0, 14))); var b = Btn("Browse mods", "Main", () => { Go("browse"); return Task.FromResult(0); }, null, "\uE774"); b.HorizontalAlignment = HorizontalAlignment.Left; body.Children.Add(b); return; }
      foreach (var g in m.State.installs.GroupBy(i => GameKey(i.manifest))) { Section(g.First().manifest.game.Called()); foreach (var i in g) body.Children.Add(Row(i.manifest)); }
    }
    void Detail(Manifest x) {
      var h = new Grid { MinHeight = 250, ClipToBounds = true }; var art = Picture(m.Art(x.game, "hero"), 1700) ?? CoverOf(x, 1100); if (art != null) { var pic = new Border { Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill }, OpacityMask = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(235, 0, 0, 0), new Point(.18, 0), new Point(.8, 0)) }; Space.Drift(pic); h.Children.Add(new Border { Child = pic, ClipToBounds = true, OpacityMask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Colors.Black, .18), new GradientStop(Colors.Black, .6), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) }, 90) }); }
      var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(28, 10, 28, 22), MaxWidth = 460 }; h.Children.Add(t); t.Children.Add(new TextBlock { Text = x.game.Called(), Foreground = new SolidColorBrush(Color.FromRgb(255, 184, 77)), FontWeight = FontWeights.SemiBold, FontSize = 15 }); var n = new TextBlock { Text = x.name, Style = (Style)Res("H1"), FontSize = 46 }; AutomationProperties.SetName(n, x.name + ", mod page"); t.Children.Add(n);
      var row = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; t.Children.Add(row); var i = m.Get(x.id); string key = GameKey(x); if (i != null && i.on && m.GameDir(x.game) != null) { var p = PlayButton(x.game); p.Margin = new Thickness(0, 0, 12, 8); row.Children.Add(p); } var b = Btn("Game page", "Ghost", () => { Go("game", key); return Task.FromResult(0); }, null, "\uE7FC"); b.Margin = new Thickness(0, 0, 0, 8); row.Children.Add(b); page.Children.Add(h);
    }
    void Preferences(List<Game> all) {
      Title("Settings", null); var o = m.State.options; Action keep = () => { try { m.SaveOptions(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Say("That couldn't be saved: " + e.Message, true); } };
      var look = Sheet("Look"); look.Children.Add(Toggle("Animations", "These stay off if animation effects are off in Windows.", Space.Moving, v => { o.motion = v; keep(); Space.Move(v && SystemParameters.ClientAreaAnimation); }));
      if (Space.Live) look.Children.Add(Toggle("Live black hole", "Drawn by your graphics card. It rests while you're in a game or another window.", o.hole, v => { o.hole = v; keep(); Space.Choose(Named<Border>("Back"), back, v); }));
      Sheet("Playing").Children.Add(Toggle("Minimize this app when a game starts", null, o.minimize, v => { o.minimize = v; keep(); }));
      if (all.Count > 0) { var f = Sheet("Game folders"); foreach (var g0 in all) { var g = g0; string dir = m.GameDir(g); var d = new DockPanel { Margin = new Thickness(0, 0, 0, 12) }; var b = Btn(dir == null ? "Choose folder" : "Change", "Ghost", () => Choose(g), "Change the folder of " + g.Called(), "\uE8B7"); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); var t = new StackPanel { Margin = new Thickness(0, 0, 16, 0) }; t.Children.Add(Text(g.Called(), "H3")); t.Children.Add(Text(dir ?? "Not found on this PC", "Note", new Thickness(0, 3, 0, 0))); d.Children.Add(t); f.Children.Add(d); } }
      var app = Sheet("This app"); app.Children.Add(Text("Version " + Manager.AppVersion + (m.AppUpdate ? ". Version " + m.Catalog.app.version + " is out." : ""), "Note", new Thickness(0, 0, 0, 14))); var row = new WrapPanel(); app.Children.Add(row);
      foreach (var b in new[] { Btn("Check for updates", "Ghost", async () => { if (await Reload()) Say(m.Offline ? "The mod site can't be reached right now." : m.AppUpdate || Updates().Count > 0 ? "There's something new. Look for the update buttons." : "Everything is up to date.", m.Offline); }, null, "\uE72C"), Btn("Open the app's data folder", "Ghost", () => { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + m.Data + "\""); return Task.FromResult(0); }, null, "\uE8B7") }) { b.Margin = new Thickness(0, 0, 12, 10); row.Children.Add(b); }
      var us = Sheet("About us"); us.Children.Add(Text("We're an AI accelerated indie studio, built with friends. We make mods, games and apps. Mixutin started it.", "Note", new Thickness(0, 0, 0, 14))); var links = new WrapPanel(); us.Children.Add(links);
      foreach (var b in new[] { Btn("Our website", "Ghost", () => { Web("https://" + Manager.Site); return Task.FromResult(0); }, null, "\uE774"), Btn("Source code", "Ghost", () => { Web("https://github.com/mixutin/mixutin-workshop"); return Task.FromResult(0); }, null, "\uE943") }) { b.Margin = new Thickness(0, 0, 12, 10); links.Children.Add(b); }
    }
    StackPanel Sheet(string title) { var p = new StackPanel(); p.Children.Add(Text(title, "H2", new Thickness(0, 0, 0, 14))); body.Children.Add(new Border { Background = (Brush)Res("Sheet"), BorderBrush = (Brush)Res("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Padding = new Thickness(26, 20, 26, 12), Margin = new Thickness(0, 0, 0, 16), Child = p }); return p; }
    UIElement Toggle(string label, string help, bool now, Action<bool> set) { var p = new StackPanel { Margin = new Thickness(0, 0, 0, 14) }; var c = new CheckBox { Content = label, IsChecked = now, Style = (Style)Res("Switch"), HorizontalAlignment = HorizontalAlignment.Left }; if (help != null) AutomationProperties.SetHelpText(c, help); c.Checked += (s, e) => set(true); c.Unchecked += (s, e) => set(false); p.Children.Add(c); if (help != null) p.Children.Add(Text(help, "Note", new Thickness(56, 2, 0, 0))); return p; }
    Button PlayButton(Game g) {
      var play = Btn("Play", "Main", () => { try { m.Play(g); m.State.options.last = Manager.Key(g); m.SaveOptions(); Space.Dive(); if (m.State.options.minimize) Window.WindowState = WindowState.Minimized; } catch (Problem e) { Say(e.Message, true); } catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is IOException || e is UnauthorizedAccessException) { Say("The game couldn't be started: " + e.Message, true); } return Task.FromResult(0); }, "Play " + g.Called(), "\uE768"); play.FontSize = 18; play.Padding = new Thickness(36, 12, 40, 12); play.Effect = new DropShadowEffect { Color = Color.FromRgb(255, 138, 58), BlurRadius = 34, ShadowDepth = 0, Opacity = .65 }; return play;
    }
    /// <summary>A mod in the library: picture, name and what you can do with it.</summary>
    UIElement Tile(Manifest x) {
      string id = x.id; var all = new StackPanel(); var card = new Border { Width = 286, Background = (Brush)Res("Sheet"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 6, 18, 14), Child = all }; Space.Glow(card); Space.Lift(card);
      var act = Actions(x, true); var b = Btn("", "Link", () => { Go("mod", null, id); return Task.FromResult(0); }, "See " + x.name); b.Padding = new Thickness(0); b.Content = new Border { Width = 283, Height = 160, CornerRadius = new CornerRadius(14, 14, 0, 0), Background = Fill(CoverOf(x, 600)) }; all.Children.Add(b);
      var t = new StackPanel { Margin = new Thickness(20, 14, 20, 20) }; all.Children.Add(t); t.Children.Add(Text(x.game.Called(), "Note")); var n = Text(x.name, "H2", new Thickness(0, 1, 0, 4)); AutomationProperties.SetName(n, x.name + ", mod"); t.Children.Add(n); t.Children.Add(new TextBlock { Text = x.summary, TextWrapping = TextWrapping.Wrap, MinHeight = 40, Margin = new Thickness(0, 0, 0, 14) }); act.HorizontalAlignment = HorizontalAlignment.Left; t.Children.Add(act); return card;
    }
    /// <summary>A mod in a list, with its switch.</summary>
    UIElement Row(Manifest x) {
      string id = x.id; var i = m.Get(id); var d = new DockPanel(); var card = new Border { Background = (Brush)Res("Sheet"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(14), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 12), Child = d }; Space.Glow(card); Space.Lift(card);
      var act = Actions(x, false); act.VerticalAlignment = VerticalAlignment.Center; act.Margin = new Thickness(16, 0, 8, 0); DockPanel.SetDock(act, Dock.Right); d.Children.Add(act); var pic = new Border { Width = 128, Height = 72, CornerRadius = new CornerRadius(9), Background = Fill(CoverOf(x, 260)) }; DockPanel.SetDock(pic, Dock.Left); d.Children.Add(pic);
      var t = new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; d.Children.Add(t); var n = Text(x.name, "H2"); n.FontSize = 19; AutomationProperties.SetName(n, x.name + ", mod"); t.Children.Add(n); t.Children.Add(Text(x.summary, "Note", new Thickness(0, 1, 0, 4))); var b = Btn(i != null && i.manifest.settings != null ? "Details and settings" : "Details", "Link", () => { Go("mod", null, id); return Task.FromResult(0); }, "See " + x.name); b.HorizontalAlignment = HorizontalAlignment.Left; t.Children.Add(b); return card;
    }
    static double Width(double w) { return Math.Max(300, Math.Min(1000, w - 56)); }
    void Fit(object s, SizeChangedEventArgs e) { foreach (FrameworkElement x in page.Children) if ("body".Equals(x.Tag)) x.Width = Width(e.NewSize.Width); }
    void Empty() {
      var p = new StackPanel { Margin = new Thickness(40, 60, 40, 0), HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 460 }; page.Children.Add(p); if (busy || !loaded) { p.Children.Add(Text("Getting the mod list", "H2")); return; }
      p.Children.Add(Text(m.Catalog == null ? "Can't get the mod list" : "No mods yet", "H2")); p.Children.Add(Text(m.Catalog == null ? "Your installed mods still work. Check your internet connection and try again." : "New mods show up here when they're out.", "Note", new Thickness(0, 8, 0, 16))); var b = Btn("Try again", "Main", () => Reload()); b.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(b);
    }
    void Header(Game g) {
      string dir = m.GameDir(g); var art = Picture(m.Art(g, "hero"), 1700); var h = new Grid { MinHeight = 300, ClipToBounds = true };
      if (art != null) { // the game's own picture, fading into space
        var side = new LinearGradientBrush(Color.FromArgb(190, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), new Point(0, 0), new Point(.62, .25)); var low = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Colors.Black, .25), new GradientStop(Colors.Black, .6), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) }, 90);
        var pic = new Border { Background = new ImageBrush(art) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Left }, OpacityMask = side }; Space.Drift(pic); h.Children.Add(new Border { Child = pic, OpacityMask = low, ClipToBounds = true });
      }
      var t = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(28, 24, 28, 12) }; h.Children.Add(t); var logo = Picture(Steam.Art(g, "logo.png"), 640);
      if (logo != null && g.copy == null) { var l = new Image { Source = logo, MaxHeight = 130, MaxWidth = 380, HorizontalAlignment = HorizontalAlignment.Left, Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 0, Opacity = .8 } }; AutomationProperties.SetName(l, g.name); t.Children.Add(l); } else { var n = Text(g.Called(), "H1"); n.MaxWidth = 460; n.HorizontalAlignment = HorizontalAlignment.Left; t.Children.Add(n); }
      if (dir == null) t.Children.Add(new TextBlock { Text = g.copy != null ? "This older version isn't on your PC yet. The mod's page helps you get it." : "This game wasn't found in Steam. If you have it somewhere else, choose its folder.", TextWrapping = TextWrapping.Wrap, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) });
      var row = new WrapPanel { Margin = new Thickness(0, 20, 0, 0) }; t.Children.Add(row); var gap = new Thickness(0, 0, 12, 8);
      if (dir != null) {
        var play = PlayButton(g);
        var o = Btn("Open game folder", "Ghost", () => { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + dir + "\""); return Task.FromResult(0); }, null, "\uE8B7"); var c = Btn("Change folder", "Ghost", () => Choose(g), null, "\uE70F"); foreach (var b in new[] { play, o, c }) { b.Margin = gap; row.Children.Add(b); }
      } else if (g.copy == null) row.Children.Add(Btn("Choose folder", "Main", () => Choose(g), null, "\uE8B7"));
      page.Children.Add(h);
    }
    Task Choose(Game g) { var d = new OpenFileDialog { Title = "Find " + g.exe, Filter = g.exe + "|" + g.exe, CheckFileExists = true }; if (Hold(() => d.ShowDialog(Window) == true)) { try { m.SetGameDir(g, Path.GetDirectoryName(d.FileName)); } catch (Problem e) { Show(); Say(e.Message, true); return Task.FromResult(0); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Show(); Say("That folder can't be used: " + e.Message, true); return Task.FromResult(0); } Show(); } return Task.FromResult(0); }

    /// <summary>Install, update or the on switch, whichever fits this mod right now.</summary>
    StackPanel Actions(Manifest x, bool tile) {
      var i = m.Get(x.id); var e = Entry(x.id); bool found = m.GameDir(x.game) != null, byHand = i == null && found && m.FoundByHand(x), newer = i != null && e != null && Rules.Newer(e.version, i.manifest.version); string id = x.id, name = x.name; var act = new StackPanel { Orientation = Orientation.Horizontal };
      if (StepsFirst(x)) { if (view != "mod") act.Children.Add(Btn(i == null ? "Set it up" : newer ? "Update" : "Get it ready", "Main", () => { Go("mod", null, id); return Nothing; }, (i == null ? "Set up " : "Get ready: ") + name, "\uE713")); if (i == null || !i.on) return act; newer = false; }
      if (i == null) { var b = found || tile && e == null ? Btn(byHand ? "Add it here" : "Install", "Main", () => Install(e), (byHand ? "Add " : "Install ") + name, "\uE896") : Btn("Choose game folder", "Ghost", () => Choose(x.game), null, "\uE8B7"); act.Children.Add(b); return act; }
      if (newer) { var b = Btn("Update to " + e.version, "Main", () => Install(e), "Update " + name + " to " + e.version, "\uE896"); b.Margin = new Thickness(0, 0, 18, 0); act.Children.Add(b); }
      var sw = new CheckBox { Content = i.on ? "On" : "Off", IsChecked = i.on, Style = (Style)Res("Switch"), VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(sw, name); act.Children.Add(sw);
      RoutedEventHandler flip = async (s, a) => { if (sw.IsChecked == true) await Foreign(id, force => Task.Run(() => m.TurnOn(id, force)), name + " is on."); else { List<string> left = null; m.Copied = false; await Do(async () => { left = await Task.Run(() => m.TurnOff(id)); }); if (left != null) Say(name + " is off." + Left(left) + m.CopyNote(id, "files that were changed"), false); } }; sw.Checked += flip; sw.Unchecked += flip; return act;
    }
    UIElement Card(Manifest x) {
      var i = m.Get(x.id); var e = Entry(x.id); var act = Actions(x, false); bool byHand = i == null && m.GameDir(x.game) != null && m.FoundByHand(x), newer = i != null && e != null && Rules.Newer(e.version, i.manifest.version); if (i != null) x = i.manifest; string id = x.id, name = x.name; bool steps = StepsFirst(x);
      var box = new StackPanel(); var card = new Border { Background = (Brush)Res("Sheet"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(16), Padding = new Thickness(26, 22, 26, 24), Margin = new Thickness(0, 0, 0, 18), Child = box }; Space.Glow(card);
      var top = new DockPanel(); box.Children.Add(top); act.VerticalAlignment = VerticalAlignment.Top; act.Margin = new Thickness(20, 0, 0, 0); DockPanel.SetDock(act, Dock.Right); top.Children.Add(act); var t = new StackPanel(); top.Children.Add(t); t.Children.Add(new TextBlock { Text = x.summary, FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 4) });
      t.Children.Add(Text(byHand ? "Already in your game. Add it here to change its settings and get updates. The app first makes a copy of what's yours." : "Version " + (i == null && e != null ? e.version : x.version) + (e == null ? ", no longer on the site" : ""), "Note")); if (newer && !string.IsNullOrEmpty(e.notes)) t.Children.Add(Text("New in " + e.version + ": " + e.notes, "Note", new Thickness(0, 4, 0, 0)));
      var links = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) }; t.Children.Add(links); links.Children.Add(Btn("On the website", "Link", () => { Web("https://" + Manager.Site + "/mods/" + id); return Task.FromResult(0); }, null, "\uE774")); if (m.HasCopies(id)) { var b = Btn("Open the copies", "Link", () => { Folder(m.Copies(id)); return Nothing; }, "Open the copies of your files from " + name, "\uE8B7"); b.Margin = new Thickness(20, 0, 0, 0); links.Children.Add(b); } Version(t, x); if (i == null) return card;
      var del = Btn("Remove", "Link", async () => { if (!Ask(m.RemoveQuestion(i) + (i.on && i.already == null ? "" : Own(x)), "Remove")) return; List<string> left = null; m.Copied = false; await Do(async () => { left = await Task.Run(() => m.Remove(id)); }); if (left != null) Say(name + " is removed." + Left(left) + m.RemoveNote(i) + (x.game.copy != null && m.GameDir(x.game) != null ? " The older copy of the game (" + Disk.Size(x.game.copy.size) + ") is still on your PC. If you don't need it, open its folder below and delete it." : ""), false); }, "Remove " + name, "\uE74D"); del.Margin = new Thickness(20, 0, 0, 0); links.Children.Add(del);
      if (HasSetup(x)) { var b = Btn(m.Done(id, "setup") ? "Set it up again" : "Set it up", m.Done(id, "setup") ? "Ghost" : "Main", () => { at = 0; Go("setup", null, id); return Nothing; }, "Set up " + name + " step by step", "\uE713"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 18, 0, 0); box.Children.Add(b); }
      if (x.guide != null && x.guide.Count > 0) { box.Children.Add(new Border { Height = 1, Background = (Brush)Res("Line"), Margin = new Thickness(0, 20, 0, 4) }); Tips(box, i); }
      if (x.variants != null) { box.Children.Add(new Border { Height = 1, Background = (Brush)Res("Line"), Margin = new Thickness(0, 20, 0, 0) }); box.Children.Add(Text(x.variants.title, "H3", new Thickness(0, 20, 0, 0))); if (!string.IsNullOrEmpty(x.variants.help)) box.Children.Add(Text(x.variants.help, "Note", new Thickness(0, 3, 0, 0))); Variants(box, i); }
      if (x.settings != null) Settings(box, i); return card;
    }
    /// <summary>What the mod's own files can't be told apart from.</summary>
    static string Own(Manifest x) { var l = (x.made ?? new List<string>()).Where(p => p.Contains("*")).Select(p => p.Substring(0, Math.Max(0, p.LastIndexOf('/')))).Distinct().ToList(); return l.Count == 0 ? "" : "\n\nIf you added files of your own to " + string.Join(" or ", l) + " after installing, copy them first. They go too."; }
    static string Left(List<string> l) { return l.Count == 0 ? "" : " " + (l.Count > 3 ? l[0] + " and " + (l.Count - 1) + " more files" : string.Join(" and ", l)) + (l.Count == 1 ? " is" : " are") + " still in the game folder, because the app didn't put " + (l.Count == 1 ? "it" : "them") + " there or something else changed " + (l.Count == 1 ? "it" : "them") + "."; }

    bool Values(Panel box, Install i, out Dictionary<Field, string> values, out Func<Field, string, bool> set) {
      Dictionary<Field, string> v; values = null; set = null; try { v = values = m.Read(i.manifest.id); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { box.Children.Add(Text("The settings can't be read right now: " + e.Message, "Note", new Thickness(0, 14, 0, 0))); return false; } string id = i.manifest.id;
      set = (f, s) => { try { m.Change(id, f, s); v[f] = s; return true; } catch (Problem e) { Say(e.Message, true); return false; } }; return true;
    }
    void Settings(Panel box, Install i) {
      Dictionary<Field, string> v; Func<Field, string, bool> set; if (!Values(box, i, out v, out set)) return;
      box.Children.Add(new Border { Height = 1, Background = (Brush)Res("Line"), Margin = new Thickness(0, 20, 0, 0) });
      foreach (var g in i.manifest.settings.groups) { box.Children.Add(Text(g.title, "H3", new Thickness(0, 20, 0, 0))); if (!string.IsNullOrEmpty(g.help)) box.Children.Add(Text(g.help, "Note", new Thickness(0, 3, 0, 0))); GroupOf(box, i, g, v, set); }
      box.Children.Add(Text("Changes are saved right away and used the next time the game starts.", "Note", new Thickness(0, 20, 0, 0)));
    }
    static bool Shown(Field f, Dictionary<Field, string> v) { if (f.need == null) return true; var o = v.Keys.FirstOrDefault(k => k.section == f.need.section && k.key == f.need.key); int n; return o == null || !int.TryParse(v[o], out n) || n >= f.need.min; }
    /// <summary>True when something else on the page shows this setting too, so the page has to be drawn again when it changes.</summary>
    static bool Counts(Manifest x, Field f) { return x.settings.groups.SelectMany(q => q.fields).Any(q => q.need != null && q.need.section == f.section && q.need.key == f.key || q.color == f.section + "." + f.key) || x.guide != null && x.guide.Any(t => t.text.Contains("{" + f.section + "." + f.key + "}")); }
    void GroupOf(Panel box, Install i, Group g, Dictionary<Field, string> v, Func<Field, string, bool> set) {
      string id = i.manifest.id; var fields = g.fields.Where(f => Shown(f, v)).ToList(); var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; box.Children.Add(wrap); var keys = fields.Where(f => f.type == "key").ToList();
      Action line = () => { wrap = new WrapPanel(); box.Children.Add(wrap); };
      foreach (var f0 in fields) { var f = f0; bool others = Counts(i.manifest, f);
        if (f.type == "choice") {
          if (fields.Count > 1) { line(); var l = Text(f.label, "Note", new Thickness(0, 6, 0, 6)); box.Children.Insert(box.Children.Count - 1, l); }
          var o1 = (f.options ?? new List<string>()).ToList(); if (v[f] != "" && !o1.Contains(v[f])) o1.Add(v[f]); // set in the game or by hand
          foreach (string o0 in o1) { string o = o0; var r = new RadioButton { Content = f.Label(o), IsChecked = v[f] == o, Style = (Style)Res("Choice"), GroupName = id + f.section + f.key }; AutomationProperties.SetName(r, f.label + ": " + f.Label(o)); r.Checked += (s, e) => { if (v[f] != o && (!set(f, o) || others)) Show(); }; wrap.Children.Add(r); }
          if (fields.Count > 1) line();
        }
        else if (f.type == "color") {
          var row = new WrapPanel(); var o1 = (f.options ?? new List<string>()).ToList(); if (v[f] != "" && !o1.Any(o => Rules.Same(o, v[f]))) o1.Add(v[f]); foreach (string o0 in o1) { string o = o0; Brush fill; try { fill = (Brush)new BrushConverter().ConvertFromString(o); } catch (Exception e) when (e is FormatException || e is NotSupportedException) { continue; } var r = new RadioButton { Background = fill, IsChecked = Rules.Same(v[f], o), Style = (Style)Res("Swatch"), GroupName = id + f.section + f.key, ToolTip = f.Label(o) }; AutomationProperties.SetName(r, f.label + ": " + f.Label(o)); r.Checked += (s, e) => { if (!Rules.Same(v[f], o) && (!set(f, o) || others)) Show(); }; row.Children.Add(r); }
          var p = new StackPanel { Margin = new Thickness(0, 0, 24, 10) }; p.Children.Add(Text(f.label, "Note", new Thickness(0, 0, 0, 4))); p.Children.Add(row); wrap.Children.Add(p);
        }
        else if (f.type == "toggle") { var c = new CheckBox { Content = f.label, IsChecked = v[f] != "0", Style = (Style)Res("Switch"), Margin = new Thickness(0, 0, 0, 14), Width = 700 }; RoutedEventHandler flip = (s, e) => { if (!set(f, c.IsChecked == true ? "1" : "0")) Show(); }; c.Checked += flip; c.Unchecked += flip; wrap.Children.Add(c); }
        else if (f.type == "text") { var tb = new TextBox { Text = v[f], MaxLength = f.max > 0 ? f.max : 200, Width = 130 }; AutomationProperties.SetName(tb, f.label); tb.LostKeyboardFocus += (s, e) => { if (v[f] != tb.Text.Trim() && !set(f, tb.Text)) tb.Text = v[f]; }; tb.KeyDown += (s, e) => { if (e.Key == Key.Enter) Keyboard.ClearFocus(); }; Brush col = (Brush)Res("Line"); if (f.color != null) try { var from = v.Keys.FirstOrDefault(q => q.section + "." + q.key == f.color); col = (Brush)new BrushConverter().ConvertFromString(from == null ? f.color : v[from]); } catch (FormatException) { } var p = new StackPanel { Margin = new Thickness(0, 0, 14, 10) }; p.Children.Add(Text(f.label, "Note", new Thickness(0, 0, 0, 4))); p.Children.Add(new Border { BorderBrush = col, BorderThickness = new Thickness(5, 1, 1, 1), CornerRadius = new CornerRadius(4), Child = tb }); wrap.Children.Add(p); }
        else if (f.type == "key") wrap.Children.Add(KeyRow(f, keys, v, others ? (y, s) => { bool ok = set(y, s); if (ok) Window.Dispatcher.BeginInvoke(new Action(Show)); return ok; } : set));
      }
      if (keys.Count > 0) { var b = Btn(keys.Count == 1 ? "Use the original key" : "Use the original keys", "Link", () => { foreach (var k in keys) if (!set(k, k.@default)) break; Show(); return Task.FromResult(0); }); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0); box.Children.Add(b); }
    }
    UIElement KeyRow(Field f, List<Field> keys, Dictionary<Field, string> v, Func<Field, string, bool> set) {
      var d = new DockPanel { Width = 270, Margin = new Thickness(0, 0, 24, 8) }; Func<string> shown = () => string.Join(" or ", v[f].Split(',').Select(s => s.Trim())); var b = new Button { Content = shown(), Style = (Style)Res("Plain"), Width = 130 }; AutomationProperties.SetName(b, f.label + ": " + shown()); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); d.Children.Add(new TextBlock { Text = f.label, VerticalAlignment = VerticalAlignment.Center });
      b.Click += (s, e) => { b.Content = "Press a key"; AutomationProperties.SetName(b, f.label + ": press a key"); AutomationProperties.SetLiveSetting(b, AutomationLiveSetting.Assertive); Announce(b); capture = k => {
        string n = KeyName(k, f); if (k != Key.Escape) { var other = keys.FirstOrDefault(o => o != f && v[o].Split(',').Any(z => Rules.Same(z.Trim(), n))); if (n == null) Say(k == Key.Enter && keys.Count > 1 ? "Enter is already used to join and pause. Pick another key." : "The game can't use that key. Pick another one.", true); else if (other != null) Say(n + " is already used for “" + other.label + "”. Pick another key.", true); else set(f, n); }
        b.Content = shown(); AutomationProperties.SetName(b, f.label + ": " + shown()); }; };
      b.LostKeyboardFocus += (s, e) => { if (capture != null) { capture = null; b.Content = shown(); AutomationProperties.SetName(b, f.label + ": " + shown()); } }; return d;
    }
    /// <summary>The name the mods use for a key, or null when it can't be used.</summary>
    static string KeyName(Key k, Field f) {
      if (k >= Key.F1 && k <= Key.F24 && Regex.IsMatch(f.@default ?? "", @"\AF\d")) return "F" + (k - Key.F1 + 1); // only mods that start with an F key know them
      if (k >= Key.A && k <= Key.Z) return k.ToString(); if (k >= Key.D0 && k <= Key.D9) return ((int)(k - Key.D0)).ToString(); if (k >= Key.NumPad0 && k <= Key.NumPad9) return "Num" + (int)(k - Key.NumPad0);
      switch (k) { case Key.Space: return "Space"; case Key.Up: return "Up"; case Key.Down: return "Down"; case Key.Left: return "Left"; case Key.Right: return "Right"; case Key.LeftShift: case Key.RightShift: return "Shift"; case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl"; case Key.Tab: return "Tab"; case Key.Back: return "Backspace"; case Key.Delete: return "Delete"; case Key.Insert: return "Insert"; case Key.Home: return "Home"; case Key.End: return "End"; case Key.PageUp: return "PageUp"; case Key.PageDown: return "PageDown"; }
      return null;
    }
    /// <summary>Opens a page by name, for pictures: home, browse, mine, settings, game, mod or setup. With :id for one mod, and :number for a part of its setup.</summary>
    public void See(string v) { var a = v.Split(':'); mod = a.Length > 1 ? a[1] : All().Select(x => x.id).FirstOrDefault(); if (a.Length > 2) int.TryParse(a[2], out at); game = All().Where(x => x.id == mod).Select(GameKey).FirstOrDefault(); Go(a[0]); }
    /// <summary>Saves a picture of the window, for tests and the website. Taken from the screen's own drawing, because WPF can't draw the black hole into a file.</summary>
    public void Scroll(double to) { Named<ScrollViewer>("Scroll").ScrollToVerticalOffset(to); }
    public void Shot(string file) {
      Window.UpdateLayout(); Window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); var w = new WindowInteropHelper(Window).Handle; double k = PresentationSource.FromVisual(Window).CompositionTarget.TransformToDevice.M11; int x = (int)(Window.ActualWidth * k), y = (int)(Window.ActualHeight * k);
      IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), pic = CreateCompatibleBitmap(screen, x, y), old = SelectObject(dc, pic); PrintWindow(w, dc, 2); SelectObject(dc, old); var b = Imaging.CreateBitmapSourceFromHBitmap(pic, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); DeleteObject(pic); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen);
      var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(file)) p.Save(f);
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc); [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr w, IntPtr dc, uint how);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int x, int y); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
  }
}
