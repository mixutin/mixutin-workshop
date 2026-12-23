// The guided parts of the window: the steps before a mod can be installed, and the questions after it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MixutinWorkshop {
  public partial class Ui {
    CopyLook copy; string copyOf = "", copyWant; bool looking, stepsOpen; Action<CopyLook> copyMoved; DispatcherTimer watch, padWatch; int at; string cantOpen = "";
    static bool Guided(Manifest x) { return x.game.copy != null || x.pack != null; }
    static bool HasSetup(Manifest x) { return x.controllers || x.variants != null || x.settings != null && x.settings.groups.Any(g => g.setup); }
    /// <summary>True when a mod can't simply be installed or switched on, so its page shows the steps.</summary>
    bool StepsFirst(Manifest x) { if (!Guided(x)) return false; var i = m.Get(x.id); return i == null || !i.on && m.Lacks(i.manifest) || Entry(x.id) != null && Rules.Newer(Entry(x.id).version, i.manifest.version) && m.Lacks(Entry(x.id).manifest); }
    static Task Nothing { get { return Task.FromResult(0); } }
    static void Folder(string dir) { Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + dir + "\""); }
    static void Reveal(string file) { Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "/select,\"" + file + "\""); }

    // ---- before installing ----
    /// <summary>One numbered step. It fills itself in from what's on the PC, so closing the app halfway loses nothing.</summary>
    StackPanel Step(int n, string title, bool done, bool open) {
      var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) }); g.ColumnDefinitions.Add(new ColumnDefinition()); var card = new Border { Background = (Brush)Res("Sheet"), BorderBrush = (Brush)Res("Line"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(16), Padding = new Thickness(22, 18, 26, 18), Margin = new Thickness(0, 0, 0, 12), Child = g }; if (open && !done) Space.Glow(card);
      var mark = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(17), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Background = (Brush)Res(done ? "Fire" : "Deep"), BorderBrush = open || done ? new SolidColorBrush(Color.FromRgb(255, 184, 77)) : (Brush)Res("Line"), BorderThickness = new Thickness(done ? 0 : 2) };
      var sign = done ? Icon("\uE73E", 16, new Thickness(0)) : new TextBlock { Text = n.ToString(), FontWeight = FontWeights.SemiBold, FontSize = 16, VerticalAlignment = VerticalAlignment.Center }; sign.HorizontalAlignment = HorizontalAlignment.Center; sign.Foreground = (Brush)Res(done ? "Burnt" : open ? "Ink" : "Soft"); mark.Child = sign; g.Children.Add(mark);
      var p = new StackPanel(); Grid.SetColumn(p, 1); g.Children.Add(p); var t = Text(title, "H2", new Thickness(0, 3, 0, 0)); t.FontSize = 19; if (!open && !done) t.Foreground = (Brush)Res("Soft"); AutomationProperties.SetName(t, "Step " + n + (done ? ", done: " : open ? ": " : ", later: ") + title); p.Children.Add(t); body.Children.Add(card); return p;
    }
    TextBlock Line(string t, double top = 6) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 0) }; }
    TextBlock Bad(string t) { var x = Line(t, 10); x.Foreground = new SolidColorBrush(Color.FromRgb(255, 170, 160)); AutomationProperties.SetLiveSetting(x, AutomationLiveSetting.Polite); return x; }
    static WrapPanel Buttons(params Button[] all) { var w = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; foreach (var b in all) if (b != null) { b.Margin = new Thickness(0, 0, 16, 6); b.VerticalAlignment = VerticalAlignment.Center; w.Children.Add(b); } return w; }
    ProgressBar Meter(double v, string name) { var b = new ProgressBar { Height = 6, Maximum = 1, Value = v, BorderThickness = new Thickness(0), Foreground = (Brush)Res("Fire"), Background = (Brush)Res("Line"), Margin = new Thickness(0, 14, 0, 0) }; AutomationProperties.SetName(b, name); return b; }

    void Steps(ModEntry e, Manifest x) {
      int n = 0; bool ready = true; stepsOpen = true; if (e != null) x = e.manifest; string id = x.id; string want = x.game.copy == null ? null : x.game.copy.manifest; if (copyOf != id || copyWant != want) { copyOf = id; copyWant = want; copy = null; cantOpen = ""; }
      body.Children.Add(Text("Get it ready", "H2", new Thickness(0, 8, 0, 4))); body.Children.Add(Text("The app remembers where you are, so you can close it and come back. The first steps can be done in any order.", "Note", new Thickness(0, 0, 0, 14)));
      if (x.game.copy != null) { bool ok = copy != null && copy.at == CopyAt.Ready && m.GameDir(x.game) != null; ready &= ok; CopyStep(++n, x, ok); }
      if (x.pack != null) { bool ok = m.HasPack(x.pack); ready &= ok; PackStep(++n, x, ok); }
      if (x.saves) { var when = m.SavesCopied(x.game); bool none = !m.HasSaves(x.game), ok = when != null || m.Done(id, "saves") || none; ready &= ok; SaveStep(++n, x, ok, when, none); }
      var i = m.Get(id); bool update = i != null && e != null && Rules.Newer(e.version, i.manifest.version); var p = Step(++n, (update ? "Update " : i != null ? "Turn on " : "Install ") + x.name, false, ready); p.Children.Add(Line(!ready ? "Finish the steps above first." : x.game.copy != null ? "This puts the mod into the older copy. Your normal game isn't touched, and you can take it out again at any time." : "Everything is here. You can take the mod out again at any time."));
      if (ready && (e != null || i != null)) p.Children.Add(Buttons(Btn(update ? "Update" : i != null ? "Turn on" : "Install", "Main", () => i != null && !update ? Foreign(force => Task.Run(() => m.TurnOn(id, force)), x.name + " is on.") : Install(e), (update ? "Update " : i != null ? "Turn on " : "Install ") + x.name, "\uE896")));
    }

    void CopyStep(int n, Manifest x, bool done) {
      var c = x.game.copy; var p = Step(n, "Get " + c.name, done, true); string dir = m.GameDir(x.game);
      if (done) { p.Children.Add(Line("It's here and it's the right version.")); p.Children.Add(Buttons(Btn("Open its folder", "Link", () => { Folder(dir); return Nothing; }, "Open the folder of " + c.name))); return; }
      if (!looking) Watch(x); if (copy == null) { p.Children.Add(Line("Looking for it on this PC.")); return; }
      var l = copy; if (l.at == CopyAt.Loading) {
        var says = Line(""); var note = Text("", "Note", new Thickness(0, 8, 0, 0)); var bar = Meter(0, "Download of the older version"); Action<CopyLook> show = k => { double f = Math.Min(1, (double)k.have / c.size); bar.Value = f; says.Text = f >= 1 ? "Almost done. Checking the files." : "Steam is downloading it: " + Disk.Size(Math.Max(k.have, 1)) + " of " + Disk.Size(c.size) + "."; note.Text = k.say != "" ? k.say : "You can close this app or do the next steps meanwhile. Keep Steam open."; };
        show(l); copyMoved = show; p.Children.Add(says); p.Children.Add(bar); p.Children.Add(note); if (l.say != "") p.Children.Add(Buttons(Ask4(x, "Ghost"))); return;
      }
      p.Children.Add(Line(x.name + " needs the version from back then. You download it from Steam with your own account. It gets a folder of its own, and your normal game stays as it is.")); if (l.say != "") p.Children.Add(Bad(l.say));
      string steam = Steam.Root(); if (steam == null) { p.Children.Add(Bad("Steam wasn't found on this PC. Install it and sign in, then come back.")); return; }
      long free = Disk.Free(steam), need = c.size - (l.at == CopyAt.Broken ? l.have : 0) + (x.pack == null ? 0 : x.pack.size + 2 * x.pack.room); bool tight = free >= 0 && free < need; string space = "It takes " + Disk.Size(need) + " with everything." + (free < 0 ? "" : " " + Disk.Drive(steam) + " has " + Disk.Size(free) + " free."); if (tight) p.Children.Add(Bad("There isn't enough space. " + space + " Make some room first.")); else p.Children.Add(Text(space, "Note", new Thickness(0, 8, 0, 0)));
      var how = new StackPanel { Margin = new Thickness(0, 12, 0, 0) }; foreach (string s in new[] { "1.  Press the button below. It copies a command and opens Steam's console.", "2.  In Steam, click the box at the bottom of the console, press Ctrl+V and then Enter.", "3.  Come back here. This page shows how far it is." }) how.Children.Add(Line(s, 3)); p.Children.Add(how);
      var code = new TextBlock { Text = Manager.Command(x.game), FontFamily = new FontFamily("Cascadia Mono, Consolas"), TextWrapping = TextWrapping.Wrap }; AutomationProperties.SetName(code, "Command for Steam: " + Manager.Command(x.game)); p.Children.Add(new Border { Background = (Brush)Res("Deep"), BorderBrush = (Brush)Res("Line"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 12, 0, 0), Child = code, HorizontalAlignment = HorizontalAlignment.Left });
      var go = Ask4(x, "Main"); go.IsEnabled = !tight; p.Children.Add(Buttons(go, Btn("I have it in another folder", "Link", () => Choose(x.game))));
    }
    /// <summary>Copies the command and opens Steam's console. The player types it in themself.</summary>
    Button Ask4(Manifest x, string style) {
      return Btn("Copy and open Steam", style, () => { try { Clipboard.SetDataObject(Manager.Command(x.game), true); } catch (System.Runtime.InteropServices.ExternalException) { Say("The command couldn't be copied. Type it into Steam's console instead.", true); }
        if (Environment.GetEnvironmentVariable("MIXUTIN_STEAM") == null) try { Web("steam://open/console"); } catch (System.ComponentModel.Win32Exception) { Say("Steam didn't open. Start it yourself, then press the button again.", true); } return Nothing; }, "Copy the command and open Steam's console", "\uE8C8");
    }
    /// <summary>Follows the download on the disk while its step is on screen.</summary>
    async void Watch(Manifest x) {
      if (looking) return; looking = true; CopyLook now = null; try { now = await Task.Run(() => m.LookForCopy(x)); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is Problem) { } finally { looking = false; }
      if ((copyOf != x.id || copyWant != x.game.copy.manifest) && view == "mod" && mod == copyOf && stepsOpen) { var other = All().FirstOrDefault(k => k.id == copyOf); if (other != null) { if (Entry(copyOf) != null) other = Entry(copyOf).manifest; if (other.game.copy != null && other.game.copy.manifest == copyWant) Watch(other); } return; }
      if (copyOf != x.id || view != "mod" || mod != x.id || !stepsOpen) return; var was = copy; if (now != null) copy = now; if (now != null && (was == null || was.at != now.at || was.say != now.say || was.dir != now.dir)) { if (!busy) Quiet(); } else if (now != null && copyMoved != null) copyMoved(now);
      if (copy != null && copy.at == CopyAt.Ready) return; if (watch == null) { watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; watch.Tick += (s, e) => { watch.Stop(); var y = All().FirstOrDefault(k => k.id == copyOf); if (view == "mod" && mod == copyOf && y != null && stepsOpen) Watch(Entry(y.id) != null ? Entry(y.id).manifest : y); }; } watch.Stop(); watch.Start();
    }

    void PackStep(int n, Manifest x, bool done) {
      var k = x.pack; var p = Step(n, "Get the files from " + k.name, done, true); if (done) { p.Children.Add(Line("The files are here and checked.")); return; }
      p.Children.Add(Line(x.name + " builds on " + k.name + (k.by == null ? "" : ", made by " + k.by) + ". The app gets it from its makers' own page on GitHub, checks it, and takes out only the files this mod needs."));
      var says = Text(Disk.Size(k.size) + " to download, " + Disk.Size(k.room) + " unpacked. If it's cut short, it goes on where it stopped.", "Note", new Thickness(0, 8, 0, 0)); p.Children.Add(says); var meter = Meter(0, "Download of " + k.name); meter.Visibility = Visibility.Collapsed; p.Children.Add(meter);
      if (cantOpen != "") p.Children.Add(Bad(cantOpen)); string file = m.PackFile(k), here = m.PackByHand(x); bool stuck = File.Exists(file) && cantOpen != "";
      var tell = new Progress<double>(v => { meter.Visibility = Visibility.Visible; meter.Value = bar.Value = v; bar.IsIndeterminate = v >= 1; says.Text = v >= 1 ? "Checking and unpacking. This takes a moment." : Disk.Size((long)Math.Max(1, v * k.size)) + " of " + Disk.Size(k.size) + ". You can close the app and go on later."; });
      Func<Func<Task>, Task> take = async job => { await Do(async () => { try { cantOpen = ""; await job(); } catch (CantOpen c) { cantOpen = c.Message; throw; } }); };
      p.Children.Add(Buttons(
        here != null ? Btn("Use the ones in the older copy", "Main", () => take(() => { says.Text = "Checking the files."; return Task.Run(() => m.TakePack(x, here)); }), null, "\uE73E") : null,
        Btn(stuck ? "Try again" : "Download", here != null ? "Ghost" : "Main", () => take(() => m.GetPack(k, tell)), (stuck ? "Try again to unpack " : "Download ") + k.name, "\uE896"),
        stuck ? Btn("Show the file", "Ghost", () => { Reveal(file); return Nothing; }) : null,
        Btn(cantOpen != "" ? "Choose the unpacked files" : "I already have it", cantOpen != "" ? "Ghost" : "Link", () => PickPack(x, take, says), "Choose the file of " + k.name + " yourself"),
        Btn("See it on GitHub", "Link", () => { Web(k.Page()); return Nothing; }, "See " + k.name + " on GitHub")));
    }
    Task PickPack(Manifest x, Func<Func<Task>, Task> take, TextBlock says) {
      var k = x.pack; string ext = System.IO.Path.GetExtension(k.File()), probe = k.Probe(); var d = new OpenFileDialog { Title = "Choose " + k.File() + (probe == null ? "" : ", or " + probe + " in the folder you unpacked it to"), Filter = k.name + "|*" + ext + (probe == null ? "" : ";" + probe), CheckFileExists = true };
      return Hold(() => d.ShowDialog(Window) == true) ? take(() => { says.Text = "Checking the files."; return Task.Run(() => m.TakePack(x, d.FileName)); }) : Nothing;
    }

    void SaveStep(int n, Manifest x, bool done, DateTime? when, bool none) {
      var p = Step(n, "Copy your saves", done, true); string id = x.id; if (none) { p.Children.Add(Line("There are no saves for this game on this PC yet, so there's nothing to copy.")); return; }
      if (when != null) { p.Children.Add(Line("Copied on " + when.Value.ToString("d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture) + ". The copy stays in the app's folder, also when you remove the mod.")); p.Children.Add(Buttons(Btn("Copy them again", "Link", () => Do(() => Task.Run(() => m.CopySaves(x.game)), "Your saves are copied.")), Btn("Open the copies", "Link", () => { Folder(m.SaveCopies(x.game)); return Nothing; }))); return; }
      if (done) { p.Children.Add(Line("Skipped.")); p.Children.Add(Buttons(Btn("Copy them after all", "Link", () => Do(() => Task.Run(() => m.CopySaves(x.game)), "Your saves are copied.")))); return; }
      p.Children.Add(Line(x.name + " uses the same saves as your normal game. A copy lets you go back if something goes wrong.")); p.Children.Add(Buttons(Btn("Copy my saves", "Main", () => Do(() => Task.Run(() => m.CopySaves(x.game)), "Your saves are copied."), null, "\uE74E"), Btn("Skip this", "Link", () => { m.SetDone(id, "saves"); Show(); return Nothing; }, "Skip copying the saves")));
    }

    // ---- after installing ----
    class Part { public string title, note; public Action<StackPanel> fill; }
    List<Part> Parts(Install i) {
      var x = i.manifest; var l = new List<Part>(); if (x.controllers) l.Add(new Part { title = "Controllers", note = "Press a button on each controller. Its box lights up, so you know who is who.", fill = Controllers });
      if (x.variants != null) l.Add(new Part { title = x.variants.title, note = x.variants.help, fill = p => Variants(p, i) });
      if (x.settings != null) foreach (var g0 in x.settings.groups.Where(g => g.setup)) { var g = g0; l.Add(new Part { title = g.title, note = g.help, fill = p => { Dictionary<Field, string> v; Func<Field, string, bool> set; if (Values(p, i, out v, out set)) GroupOf(p, i, g, v, set); } }); }
      if (x.guide != null && x.guide.Count > 0) l.Add(new Part { title = "How to play", fill = p => Tips(p, i) }); return l;
    }
    void SetupPage(Manifest x) {
      var i = m.Get(x.id); var all = Parts(i); string id = x.id; at = Math.Max(0, Math.Min(at, all.Count - 1)); var part = all[at]; bool last = at == all.Count - 1; Title("Set up " + x.name, "Everything is saved right away, and you can change it later.");
      var dots = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) }; for (int k = 0; k < all.Count; k++) dots.Children.Add(new Border { Width = k == at ? 34 : 14, Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, Background = (Brush)Res(k <= at ? "Fire" : "Line") }); dots.Children.Add(Text(at + 1 + " of " + all.Count, "Note", new Thickness(8, 0, 0, 0))); body.Children.Add(dots);
      var box = new StackPanel(); var card = new Border { Background = (Brush)Res("Sheet"), BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(16), Padding = new Thickness(28, 22, 28, 26), MinHeight = 250, Child = box }; Space.Glow(card); body.Children.Add(card); var t = Text(part.title, "H2"); AutomationProperties.SetName(t, part.title + ", " + (at + 1) + " of " + all.Count); box.Children.Add(t); if (!string.IsNullOrEmpty(part.note)) box.Children.Add(Text(part.note, "Note", new Thickness(0, 4, 0, 4))); part.fill(box);
      Func<Task> finish = () => { m.SetDone(id, "setup"); Go("mod", null, id); Say(x.name + " is ready. Press Play to start the game.", false); return Nothing; }; Action<int> move = to => { at = to; Go("setup", null, id); };
      body.Children.Add(Buttons(at > 0 ? Btn("Back", "Ghost", () => { move(at - 1); return Nothing; }) : null, last ? Btn("Finish", "Main", finish) : Btn("Next", "Main", () => { move(at + 1); return Nothing; }), last ? null : Btn("Skip the rest", "Link", finish)));
    }
    /// <summary>One choice for the whole mod. Picking another one swaps its files right away.</summary>
    void Variants(Panel p, Install i) {
      var x = i.manifest.variants; string id = i.manifest.id; var now = x.Of(i.variant); var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; p.Children.Add(row);
      foreach (var o0 in x.options) { var o = o0; var r = new RadioButton { Content = o.label, IsChecked = o == now, Style = (Style)Res("Choice"), GroupName = id + " variant" }; AutomationProperties.SetName(r, x.title + ": " + o.label); r.Checked += async (s, e) => { if (o == now) return; await Do(() => Task.Run(() => m.Pick(id, o.id)), o.label + " is set. The game uses it the next time it starts."); Show(); }; row.Children.Add(r); }
      if (!string.IsNullOrEmpty(now.text)) p.Children.Add(Line(now.text, 10));
    }
    /// <summary>A word of warning when the game has changed since the mod was made.</summary>
    void Version(Panel p, Manifest x) { string v = m.OtherVersion(x); if (v != null) p.Children.Add(Bad(x.name + " was made for version " + x.game.madeFor + " of the game, and you have " + v + ". It may still work. If something is wrong, turn it off here.")); }
    /// <summary>How the mod is used, with the player's own keys filled in.</summary>
    void Tips(Panel p, Install i) {
      Dictionary<Field, string> v; try { v = m.Read(i.manifest.id); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { v = new Dictionary<Field, string>(); }
      if (view == "setup") Version(p, i.manifest);
      foreach (var t in i.manifest.guide ?? new List<Tip>()) { p.Children.Add(Text(t.title, "H3", new Thickness(0, 14, 0, 0))); p.Children.Add(Line(Regex.Replace(t.text, @"\{([a-z0-9_]+)\.([a-z0-9_]+)\}", k => { var f = v.Keys.FirstOrDefault(y => y.section == k.Groups[1].Value && y.key == k.Groups[2].Value); return f == null ? "" : f.Label(v[f]); }), 3)); }
    }
    void Controllers(StackPanel p) {
      var row = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; p.Children.Add(row); var boxes = new List<Border>(); var says = new List<TextBlock>(); var buzz = new List<Button>(); var line = Line("", 8); AutomationProperties.SetLiveSetting(line, AutomationLiveSetting.Polite);
      for (int k = 0; k < 4; k++) { int n = k; var s = new StackPanel { Margin = new Thickness(18, 14, 18, 12) }; s.Children.Add(new TextBlock { Text = "Player " + (n + 1), FontSize = 17, FontWeight = FontWeights.SemiBold }); var t = Text("", "Note", new Thickness(0, 4, 0, 8)); says.Add(t); s.Children.Add(t); var b = Btn("Shake it", "Link", () => Pads.Buzz(n), "Shake the controller of player " + (n + 1)); b.HorizontalAlignment = HorizontalAlignment.Left; buzz.Add(b); s.Children.Add(b); var box = new Border { Width = 176, CornerRadius = new CornerRadius(12), Background = (Brush)Res("Deep"), BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 12, 12), Child = s }; boxes.Add(box); row.Children.Add(box); }
      p.Children.Add(line); bool sony = Pads.PlayStation(); string lastLine = null; var gold = new SolidColorBrush(Color.FromRgb(255, 184, 77));
      Action<int[]> show = r => { for (int k = 0; k < 4; k++) { says[k].Text = r[k] == 0 ? "No controller" : r[k] == 2 ? "This one!" : "Connected"; boxes[k].BorderBrush = r[k] == 2 ? gold : (Brush)Res(r[k] == 1 ? "Blue" : "Line"); boxes[k].Opacity = r[k] == 0 ? .6 : 1; buzz[k].Visibility = r[k] == 0 ? Visibility.Hidden : Visibility.Visible; } int c = r.Count(q => q > 0); string say = c == 0 ? "No controllers are connected. Connect one and it shows up here." : Count(c, "controller") + " connected."; if (say != lastLine) line.Text = lastLine = say; };
      show(Pads.See()); p.Children.Add(Text("To change the order, disconnect them all and connect player 1's first.", "Note", new Thickness(0, 4, 0, 0)));
      p.Children.Add(Line(sony ? "A PlayStation controller is connected, but games like this one can't use it yet. DS4Windows, a free program, makes it work." : "PS4 and PS5 controllers need DS4Windows, a free program that makes games see them.", 16)); p.Children.Add(Buttons(Btn("Get DS4Windows", sony ? "Main" : "Ghost", () => { Web("https://" + Manager.Site + "/ds4windows"); return Nothing; }, null, "\uE774")));
      if (padWatch != null) padWatch.Stop(); var mine = padWatch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; bool reading = false; mine.Tick += async (s, e) => { if (!row.IsVisible && row.IsLoaded || mine != padWatch || view != "setup") { mine.Stop(); return; } if (reading || !Window.IsActive) return; reading = true; var r = await Task.Run(() => Pads.See()); reading = false; show(r); }; mine.Start();
    }
  }
}
