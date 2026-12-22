// Everything that isn't the window: finding games, downloading mods, and putting files in and out of a game folder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MixutinWorkshop {
  // ---- what the site sends (property names match the JSON) ----
  public class Catalog { public int format { get; set; } public Release app { get; set; } public List<ModEntry> mods { get; set; } }
  public class Release { public string version { get; set; } public string sha256 { get; set; } public long size { get; set; } public string notes { get; set; } public string released { get; set; } }
  public class ModEntry : Release { public Manifest manifest { get; set; } public string cover { get; set; } public int downloads { get; set; } }
  public class Options { public bool? motion { get; set; } public bool hole { get; set; } = true; public bool minimize { get; set; } public string last { get; set; } }
  public class Manifest {
    public int format { get; set; } public string id { get; set; } public string name { get; set; } public string version { get; set; } public string author { get; set; } public string summary { get; set; }
    public Game game { get; set; } public List<ModFile> files { get; set; } public List<string> leftovers { get; set; } public Settings settings { get; set; }
  }
  public class Game { public string name { get; set; } public int steamAppId { get; set; } public string exe { get; set; } }
  /// <summary>marker: text inside every version of our own file, so a copy that was put there by hand is recognised. keep: a settings file, which is saved when the mod is turned off.</summary>
  public class ModFile { public string path { get; set; } public string marker { get; set; } public bool keep { get; set; } }
  public class Settings { public string file { get; set; } public List<Group> groups { get; set; } }
  public class Group { public string title { get; set; } public string help { get; set; } public List<Field> fields { get; set; } }
  public class Field { public string type { get; set; } public string section { get; set; } public string key { get; set; } public string label { get; set; } public string @default { get; set; } public int max { get; set; } public string color { get; set; } public List<string> options { get; set; } }

  // ---- what this PC remembers ----
  public class State { public List<Install> installs { get; set; } = new List<Install>(); public Dictionary<string, string> gameFolders { get; set; } = new Dictionary<string, string>(); public Options options { get; set; } = new Options(); }
  public class Install {
    public string gameDir { get; set; } public Manifest manifest { get; set; } public List<Placed> files { get; set; } = new List<Placed>();
    public bool on { get; set; } /// <summary>true while files are being moved. Still true at the next start means it was cut short.</summary>
    public bool busy { get; set; }
  }
  public class Placed { public string path { get; set; } public string sha256 { get; set; } public bool keep { get; set; } public string marker { get; set; } public bool backup { get; set; }
    /// <summary>The hash of the version before this one. During an update either may be on disk.</summary>
    public string before { get; set; } }

  /// <summary>A problem to show as it is: says what happened and what to do.</summary>
  public class Problem : Exception { public Problem(string m, Exception inner = null) : base(m, inner) { } }
  /// <summary>The game folder has files that aren't ours where the mod's files go.</summary>
  public class ForeignFiles : Problem { public ForeignFiles(IEnumerable<string> f) : base("This game already has " + string.Join(" and ", f) + ", probably from another mod.") { } }

  public static class Rules {
    public static readonly Regex Id = new Regex(@"\A[a-z0-9][a-z0-9-]{0,63}\z"), Ver = new Regex(@"\A\d{1,3}\.\d{1,3}\.\d{1,3}\z"), Sha = new Regex(@"\A[0-9a-f]{64}\z");
    static readonly Regex Part = new Regex(@"\A(?!(?i:con|prn|aux|nul|com\d|lpt\d)(\.|\z))[A-Za-z0-9_\-. ()]{1,80}(?<![. ])\z");
    /// <summary>A path inside a folder: no drive, no "..", nothing Windows treats specially.</summary>
    public static bool SafePath(string p) { return !string.IsNullOrEmpty(p) && p.Length < 200 && p.Split('/').All(x => x != ".." && Part.IsMatch(x)); }
    public static string Inside(string dir, string rel) {
      if (!SafePath(rel)) throw new Problem("This mod has a file with a name that isn't allowed: " + rel);
      string root = Path.GetFullPath(dir).TrimEnd('\\') + "\\", full = Path.GetFullPath(Path.Combine(root, rel.Replace('/', '\\')));
      if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Problem("This mod tried to put a file outside the game folder: " + rel);
      return full;
    }
    public static void Check(Manifest m) {
      bool ok = m != null && m.format == 1 && m.id != null && Id.IsMatch(m.id) && m.version != null && Ver.IsMatch(m.version) && !string.IsNullOrWhiteSpace(m.name)
        && m.game != null && !string.IsNullOrWhiteSpace(m.game.name) && SafePath(m.game.exe) && m.files != null && m.files.Count > 0 && m.files.All(f => f != null && SafePath(f.path))
        && m.files.Select(f => f.path.ToLowerInvariant()).Distinct().Count() == m.files.Count && !m.files.Any(f => Same(f.path, m.game.exe))
        && (m.leftovers == null || m.leftovers.All(SafePath)) && (m.settings == null || (m.files.Any(f => f.keep && f.path == m.settings.file) && m.settings.groups != null && m.settings.groups.All(g => g != null && g.fields != null && g.fields.All(f => f != null && f.type != null && !string.IsNullOrEmpty(f.section) && !string.IsNullOrEmpty(f.key) && f.label != null))));
      if (!ok) throw new Problem((m == null || m.name == null ? "This mod" : m.name) + " can't be read by this version of the app. Update the app and try again.");
    }
    public static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    public static bool Newer(string a, string b) { Version x, y; return Version.TryParse(a, out x) && Version.TryParse(b, out y) && x > y; }
    public static string Hash(string file) { using (var s = File.OpenRead(file)) return Hash(s); }
    public static string Hash(Stream s) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant(); }
  }

  public static class Steam {
    public static string Root() {
      string test = Environment.GetEnvironmentVariable("MIXUTIN_STEAM"); if (!string.IsNullOrEmpty(test)) return test;
      using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) { var p = k == null ? null : k.GetValue("SteamPath") as string; return p == null ? null : p.Replace('/', '\\'); }
    }
    static IEnumerable<string> Values(string text, string key) { return Regex.Matches(text, "\"" + key + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase).Cast<Match>().Select(m => Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1")); }
    public static string Find(Game g) {
      try {
        string root = Root(); if (root == null || g.steamAppId <= 0) return null; var libs = new List<string> { root }; string list = Path.Combine(root, @"steamapps\libraryfolders.vdf");
        if (File.Exists(list)) libs.AddRange(Values(File.ReadAllText(list), "path"));
        foreach (string lib in libs.Distinct(StringComparer.OrdinalIgnoreCase)) {
          string acf = Path.Combine(lib, @"steamapps\appmanifest_" + g.steamAppId + ".acf"); if (!File.Exists(acf)) continue;
          string name = Values(File.ReadAllText(acf), "installdir").FirstOrDefault(); if (string.IsNullOrEmpty(name)) continue;
          string dir = Path.Combine(lib, @"steamapps\common", name); if (File.Exists(Path.Combine(dir, g.exe))) return dir;
        }
      } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
      return null;
    }
    /// <summary>The game's own artwork, already on this PC because Steam shows it in the library.</summary>
    public static string Art(Game g, string file) {
      try { string root = Root(); if (root == null) return null; string dir = Path.Combine(root, @"appcache\librarycache", g.steamAppId.ToString()); return !Directory.Exists(dir) ? null : Directory.GetFiles(dir, file, SearchOption.AllDirectories).FirstOrDefault(); }
      catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; }
    }
  }

  /// <summary>Reads and changes values in an .ini file and leaves everything else in it alone.</summary>
  public class Ini {
    readonly List<string> lines; public Ini(string text) { lines = text.Replace("\r\n", "\n").Split('\n').ToList(); if (lines.Count > 0 && lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1); }
    public static Ini Load(string file) { return new Ini(File.ReadAllText(file, Encoding.Default)); }
    static string Section(string l) { l = l.Trim(); int e = l.IndexOf(']'); return l.StartsWith("[") && e > 0 ? l.Substring(1, e - 1).Trim() : null; }
    static string Key(string l) { int e = l.IndexOf('='); return e < 1 || l.TrimStart().StartsWith(";") ? null : l.Substring(0, e).Trim(); }
    int Find(string section, string key, out int end) { string s = null; end = -1; for (int i = 0; i < lines.Count; i++) { string h = Section(lines[i]); if (h != null) { s = h; if (Rules.Same(s, section)) end = i + 1; continue; } if (s == null || !Rules.Same(s, section)) continue; if (lines[i].Trim() != "") end = i + 1; if (Rules.Same(Key(lines[i]) ?? "", key)) return i; } return -1; }
    public string Get(string section, string key) { int e, i = Find(section, key, out e); return i < 0 ? null : lines[i].Substring(lines[i].IndexOf('=') + 1).Trim(); }
    public void Set(string section, string key, string value) { int e, i = Find(section, key, out e); string l = key + "=" + value; if (i >= 0) lines[i] = l; else if (e >= 0) lines.Insert(e, l); else { lines.Add("[" + section + "]"); lines.Add(l); } }
    /// <summary>Puts the values of an older file into this one.</summary>
    public void Take(Ini old) { string s = null; foreach (string l in old.lines) { string h = Section(l); if (h != null) { s = h; continue; } string k = Key(l); if (s != null && k != null) Set(s, k, old.Get(s, k)); } }
    public override string ToString() { return string.Join("\r\n", lines) + "\r\n"; }
    public byte[] Bytes() { return Encoding.Default.GetBytes(ToString()); }
  }

  public class Manager {
    public readonly string Data, Server; public State State = new State(); public Catalog Catalog; readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8 << 20 };
    static readonly HttpClient http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(60) };
    public const string AppVersion = AppInfo.Version;

    public Manager(string data = null, string server = null) {
      Data = data ?? Environment.GetEnvironmentVariable("MIXUTIN_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MixutinWorkshop");
      Server = (server ?? Environment.GetEnvironmentVariable("MIXUTIN_SERVER") ?? "https://0x11a.org").TrimEnd('/'); Directory.CreateDirectory(Data);
      if (!http.DefaultRequestHeaders.Contains("User-Agent")) http.DefaultRequestHeaders.Add("User-Agent", "MixutinWorkshop/" + AppVersion);
      string f = StateFile; if (!File.Exists(f) && !File.Exists(f + ".bak")) return;
      foreach (string x in new[] { f, f + ".bak" }) try { if (!File.Exists(x)) continue; var s = json.Deserialize<State>(File.ReadAllText(x)); if (s == null || s.installs == null || s.installs.Any(i => i == null || i.manifest == null || i.files == null || i.gameDir == null)) continue; if (s.gameFolders == null) s.gameFolders = new Dictionary<string, string>(); if (s.options == null) s.options = new Options(); State = s; return; } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is IOException) { }
      throw new Problem("The list of installed mods can't be read (" + f + "). Nothing was changed. Ask for help on GitHub and keep that file.");
    }
    string StateFile { get { return Path.Combine(Data, "state.json"); } }
    string Package(Manifest m) { return Path.Combine(Data, "packages", m.id + "-" + m.version + ".zip"); }
    string Kept(string id, string path) { return Rules.Inside(Path.Combine(Data, "saved", id), path); }
    string Backup(string dir, string id, string path) { using (var s = new MemoryStream(Encoding.UTF8.GetBytes(Path.GetFullPath(dir).TrimEnd('\\').ToLowerInvariant()))) return Rules.Inside(Path.Combine(Data, "originals", Rules.Hash(s).Substring(0, 12), id), path); }
    /// <summary>Replaces a file in one step. The new contents are on the disk before the old ones go, so a power cut leaves one or the other.</summary>
    static void Write(string file, byte[] b, string spare = null) {
      Directory.CreateDirectory(Path.GetDirectoryName(file)); string t = file + ".mixtmp";
      try { using (var s = new FileStream(t, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.WriteThrough)) { s.Write(b, 0, b.Length); s.Flush(true); } if (File.Exists(file)) { File.SetAttributes(file, FileAttributes.Normal); File.Replace(t, file, spare, true); } else File.Move(t, file); } catch { try { File.Delete(t); } catch (IOException) { } throw; }
    }
    static void Gone(string file) { if (!File.Exists(file)) return; File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); }
    void Save() { Write(StateFile, Encoding.UTF8.GetBytes(json.Serialize(State)), StateFile + ".bak"); }

    // ---- the site ----
    /// <summary>Gets the list from the site. Without a connection the last list stays.</summary>
    public async Task LoadCatalog() {
      string text; Checked = DateTime.UtcNow;
      try { using (var stop = new System.Threading.CancellationTokenSource(10000)) using (var r = await http.GetAsync(Server + "/api/catalog", stop.Token)) { r.EnsureSuccessStatusCode(); text = await r.Content.ReadAsStringAsync(); } }
      catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException) { Offline = true; if (Catalog != null || LoadSaved()) return; throw new Problem("Can't reach the mod site. Check your internet connection and try again.", e); }
      var c = Parse(text); if (c == null) throw new Problem("The mod site sent something this app can't read. Get the newest app from 0x11a.org.");
      Catalog = c; Offline = false; Write(Path.Combine(Data, "catalog.json"), Encoding.UTF8.GetBytes(text));
    }
    /// <summary>Shows the list from last time, so the app opens without waiting for the internet.</summary>
    public bool LoadSaved() { string f = Path.Combine(Data, "catalog.json"); try { if (File.Exists(f)) Catalog = Parse(File.ReadAllText(f)); } catch (IOException) { } return Catalog != null; }
    Catalog Parse(string text) {
      Catalog c; try { c = json.Deserialize<Catalog>(text); } catch (Exception) { return null; } if (c == null || c.format != 1 || c.mods == null) return null;
      c.mods = c.mods.Where(m => { try { if (m == null) return false; Rules.Check(m.manifest); return m.manifest.version == m.version && Rules.Sha.IsMatch(m.sha256 ?? ""); } catch (Problem) { return false; } }).ToList(); return c;
    }
    static readonly Regex cover = new Regex(@"^/shots/([a-z0-9-]{1,80}\.(jpg|png))$");
    /// <summary>The picture of a mod when it's already on this PC, or null.</summary>
    public string Cover(ModEntry e) { string f = e == null ? null : CoverFile(e); return f != null && File.Exists(f) ? f : null; }
    string CoverFile(ModEntry e) { var x = cover.Match(e.cover ?? ""); return x.Success ? Path.Combine(Data, "covers", e.version + "-" + x.Groups[1].Value) : null; }
    static readonly Dictionary<string, string> ArtNames = new Dictionary<string, string> { { "tall", "library_600x900.jpg" }, { "hero", "library_hero.jpg" } };
    static string ArtName(Game g, string kind) { return "steam-" + g.steamAppId + "-" + kind + ".jpg"; }
    string ArtFile(Game g, string kind) { return Path.Combine(Data, "covers", ArtName(g, kind)); }
    /// <summary>The game's own art, tall or hero: from Steam on this PC, or the site's copy for people who don't have the game there.</summary>
    public string Art(Game g, string kind) { string f = Steam.Art(g, ArtNames[kind]); if (f != null) return f; f = ArtFile(g, kind); return File.Exists(f) ? f : null; }
    /// <summary>Gets pictures that aren't here yet, once per version. A missing picture is no reason to complain.</summary>
    public async Task<bool> GetCovers() {
      bool any = false; if (Catalog == null || Offline) return false;
      var want = Catalog.mods.Select(e => new { url = e.cover, file = CoverFile(e) }).Concat(Catalog.mods.Where(e => e.manifest.game.steamAppId > 0).SelectMany(e => new[] { "tall", "hero" }.Where(k => Steam.Art(e.manifest.game, ArtNames[k]) == null).Select(k => new { url = "/shots/" + ArtName(e.manifest.game, k), file = ArtFile(e.manifest.game, k) }))).Where(x => x.file != null).GroupBy(x => x.file).Select(x => x.First()).ToList();
      foreach (var e in want) { string f = e.file; if (File.Exists(f)) continue; try { using (var stop = new System.Threading.CancellationTokenSource(10000)) using (var r = await http.GetAsync(Server + e.url, stop.Token)) { if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > 2000000) continue; var b = await r.Content.ReadAsByteArrayAsync(); if (b.Length > 2000000 || !(b.Length > 100 && (b[0] == 0xFF && b[1] == 0xD8 || b[0] == 0x89 && b[1] == (byte)'P'))) continue; Write(f, b); any = true; } } catch (Exception x) when (x is HttpRequestException || x is OperationCanceledException || x is IOException || x is UnauthorizedAccessException) { } }
      return any;
    }
    public void SaveOptions() { Save(); }
    public DateTime Checked { get; private set; }
    /// <summary>True while a download runs. Nothing in a game has been touched yet, so the app may close.</summary>
    public bool Downloading { get; private set; }
    public bool Offline { get; private set; }

    /// <summary>Downloads a file and only keeps it when its size and contents are what the site promised.</summary>
    async Task Download(string path, Release want, string file, IProgress<double> progress) {
      if (!Rules.Sha.IsMatch(want.sha256 ?? "") || want.size <= 0 || want.size > 1L << 32) throw new Problem("The mod site sent something this app can't read. Try again later.");
      Directory.CreateDirectory(Path.GetDirectoryName(file)); string t = file + ".part"; Downloading = true;
      try {
        using (var r = await http.GetAsync(Server + path, HttpCompletionOption.ResponseHeadersRead)) {
          r.EnsureSuccessStatusCode();
          using (var i = await r.Content.ReadAsStreamAsync()) using (var o = File.Create(t)) { var b = new byte[81920]; long at = 0; int n; while (true) { var read = i.ReadAsync(b, 0, b.Length); if (await Task.WhenAny(read, Task.Delay(Patience)) != read) { var _ = read.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted); throw new HttpRequestException("stalled"); } if ((n = await read) == 0) break; at += n; if (at > want.size) break; await o.WriteAsync(b, 0, n); if (progress != null) progress.Report((double)at / want.size); } }
        }
        if (new FileInfo(t).Length != want.size || Rules.Hash(t) != want.sha256) throw new Problem("The download was damaged on the way, so it was thrown away. Try again.");
        File.Delete(file); File.Move(t, file);
      } catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || (e is IOException && !(e is FileNotFoundException))) { throw new Problem("The download didn't finish. Check your internet connection and try again.", e); }
      finally { Downloading = false; try { File.Delete(t); } catch (IOException) { } }
    }
    /// <summary>How long a download may stand still, in milliseconds.</summary>
    public static int Patience = 30000;

    // ---- games ----
    public string GameDir(Game g) { string d; if (State.gameFolders.TryGetValue(g.steamAppId + "/" + g.exe, out d) && File.Exists(Path.Combine(d, g.exe))) return d; return Steam.Find(g); }
    public void SetGameDir(Game g, string dir) {
      if (!File.Exists(Path.Combine(dir, g.exe))) throw new Problem("That folder doesn't have " + g.exe + " in it. Pick the folder where the game is installed.");
      if (State.installs.Any(i => i.on && i.manifest.game.exe == g.exe && !SameDir(i.gameDir, dir) && HasGame(i))) throw new Problem("Turn this game's mods off first, then change the folder.");
      State.gameFolders[g.steamAppId + "/" + g.exe] = Path.GetFullPath(dir); Save(); foreach (var i in State.installs.Where(i => i.manifest.game.exe == g.exe && i.manifest.game.steamAppId == g.steamAppId).ToList()) Follow(i, true);
    }
    static bool HasGame(Install i) { return File.Exists(Path.Combine(i.gameDir, i.manifest.game.exe)); }
    /// <summary>When a game has been moved, moves our record and the kept originals along. False when the game can't be found, or when
    /// only another copy, without the mod, was found; then only the person can say which one counts.</summary>
    public bool Follow(Install i, bool chosen = false) {
      if (!(i.on || i.busy) || HasGame(i)) return true; string to = GameDir(i.manifest.game); if (to == null) return false; string id = i.manifest.id;
      if (!i.files.Any(p => File.Exists(Rules.Inside(to, p.path)))) { // another copy of the game, without the mod
        if (!chosen) return false;
        foreach (var p in i.files.Where(p => p.keep)) { string mine = Rules.Inside(i.gameDir, p.path); if (File.Exists(mine)) Write(Kept(id, p.path), File.ReadAllBytes(mine)); }
        i.gameDir = to; i.on = i.busy = false; i.files.Clear(); Save(); return true; // the originals of the old copy stay in our folder
      }
      string a = Path.GetDirectoryName(Backup(i.gameDir, id, "x")), b = Path.GetDirectoryName(Backup(to, id, "x"));
      if (Directory.Exists(a)) { if (Directory.Exists(b)) Directory.Move(b, Spare(b)); Directory.CreateDirectory(Path.GetDirectoryName(b)); Directory.Move(a, b); }
      i.gameDir = to; Save(); return true;
    }
    static string Spare(string path) { string n = path + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss"); for (int k = 1; File.Exists(n) || Directory.Exists(n); k++) n = path + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + k; return n; }
    void MustFollow(Install i) { if (!Follow(i)) throw new Problem("Can't find " + i.manifest.game.name + " where it was (" + i.gameDir + "). Connect the drive it's on, or choose its new folder. The mod is still in the game."); }
    public static bool Running(Game g) { var p = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(g.exe)); foreach (var x in p) x.Dispose(); return p.Length > 0; }
    static void NotRunning(Game g) { if (Running(g)) throw new Problem("Close " + g.name + " first, then try again."); }
    static bool SameDir(string a, string b) { return Rules.Same(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\')); }
    public void Play(Game g) {
      string dir = GameDir(g); if (dir == null) throw new Problem("Can't find " + g.name + " on this PC."); string steam = Steam.Find(g);
      if (steam != null && SameDir(steam, dir)) Process.Start(new ProcessStartInfo("steam://rungameid/" + g.steamAppId) { UseShellExecute = true });
      else Process.Start(new ProcessStartInfo(Path.Combine(dir, g.exe)) { WorkingDirectory = dir, UseShellExecute = true });
    }

    // ---- mods ----
    public Install Get(string id) { return State.installs.FirstOrDefault(i => i.manifest.id == id); }

    /// <summary>Installs a mod from the site, or updates it. Your settings are carried over.</summary>
    public async Task Add(ModEntry m, bool replaceForeign = false, IProgress<double> progress = null) {
      string dir = GameDir(m.manifest.game); if (dir == null) throw new Problem("Can't find " + m.manifest.game.name + " on this PC. Choose its folder first.");
      NotRunning(m.manifest.game); string zip = Package(m.manifest);
      if (!File.Exists(zip) || Rules.Hash(zip) != m.sha256) await Download("/download/" + m.manifest.id + "/" + m.version, m, zip, progress);
      Put(zip, dir, replaceForeign);
    }
    public void TurnOn(string id, bool replaceForeign = false) { var i = Get(id); if (i == null) throw new Problem("That mod isn't installed."); string dir = GameDir(i.manifest.game) ?? i.gameDir; Put(Package(i.manifest), dir, replaceForeign); }

    static readonly Encoding Latin = Encoding.GetEncoding(28591);
    static bool Marked(string file, string marker) { return !string.IsNullOrEmpty(marker) && new FileInfo(file).Length < 64 << 20 && Latin.GetString(File.ReadAllBytes(file)).Contains(marker); }

    /// <summary>Puts a package's files into the game folder. Either everything is in place afterwards or everything is as it was.</summary>
    public void Put(string zip, string dir, bool replaceForeign) {
      Manifest m; var data = new Dictionary<string, byte[]>();
      if (!File.Exists(zip)) throw new Problem("The mod's files are missing from this PC. Remove the mod and install it again.");
      try {
        using (var z = ZipFile.OpenRead(zip)) {
          Func<string, byte[]> read = n => { var e = z.GetEntry(n); if (e == null) throw new Problem("The mod's package isn't complete: " + n + " is missing."); if (e.Length > 1L << 30) throw new Problem("The mod's package is too big."); using (var s = e.Open()) using (var o = new MemoryStream()) { s.CopyTo(o); return o.ToArray(); } };
          m = json.Deserialize<Manifest>(Encoding.UTF8.GetString(read("mod.json"))); Rules.Check(m); foreach (var f in m.files) data[f.path] = read("files/" + f.path);
        }
      } catch (InvalidDataException e) { throw new Problem("The mod's package is damaged. Remove the mod and install it again.", e); }
      NotRunning(m.game); if (!File.Exists(Path.Combine(dir, m.game.exe))) throw new Problem("Can't find " + m.game.exe + " in " + dir + ".");
      foreach (var o in State.installs.Where(o => o.on && o.manifest.id != m.id && SameDir(o.gameDir, dir))) if (o.files.Any(a => m.files.Any(b => Rules.Same(a.path, b.path)))) throw new Problem(m.name + " and " + o.manifest.name + " use the same files, so only one can be on. Turn " + o.manifest.name + " off first.");
      var old = Get(m.id); if (old != null) MustFollow(old); if (old != null && old.on && !SameDir(old.gameDir, dir)) { TurnOff(m.id); old = Get(m.id); }

      // Decide what happens to each file before touching anything.
      var next = new Install { gameDir = dir, manifest = m, on = true, busy = true }; var foreign = new List<string>(); var before = new Dictionary<string, byte[]>(); var save = new HashSet<string>();
      bool byHand = m.files.Any(f => { string to = Rules.Inside(dir, f.path); return File.Exists(to) && Marked(to, f.marker); });
      foreach (var f in m.files) {
        string to = Rules.Inside(dir, f.path), kept = Kept(m.id, f.path); byte[] b = data[f.path]; bool there = File.Exists(to); var was = old != null && old.on ? old.files.FirstOrDefault(x => Rules.Same(x.path, f.path)) : null;
        string now = there ? Rules.Hash(to) : null;
        bool ours = there && (f.keep ? was != null || byHand : now == Hash(b) || (was != null && (now == was.sha256 || now == was.before)) || Marked(to, f.marker));
        var p = new Placed { path = f.path, keep = f.keep, marker = f.marker, backup = was != null && was.backup, before = there && ours ? now : null }; before[f.path] = there ? File.ReadAllBytes(to) : null;
        if (f.keep) { var ini = new Ini(Encoding.Default.GetString(b)); if (ours) ini.Take(Ini.Load(to)); else if (File.Exists(kept)) ini.Take(Ini.Load(kept)); b = data[f.path] = ini.Bytes(); }
        p.sha256 = Hash(b); if (there && !ours) { foreign.Add(f.path); save.Add(f.path); p.backup = true; }
        next.files.Add(p);
      }
      if (foreign.Count > 0 && !replaceForeign) throw new ForeignFiles(foreign);
      var gone = old != null && old.on ? old.files.Where(x => !m.files.Any(f => Rules.Same(f.path, x.path))).ToList() : new List<Placed>();

      next.files.AddRange(gone); // listed until they are out, so a cut-short update still knows about them
      foreach (string p in save) { string o = Backup(dir, m.id, p); if (File.Exists(o) && !File.ReadAllBytes(o).SequenceEqual(before[p])) File.Move(o, Spare(o)); Write(o, before[p]); }
      int at = old == null ? -1 : State.installs.IndexOf(old); if (at < 0) State.installs.Add(next); else State.installs[at] = next; Save();
      try { foreach (var f in m.files) if (before[f.path] == null || !before[f.path].SequenceEqual(data[f.path])) Write(Rules.Inside(dir, f.path), data[f.path]); next.busy = false; Save(); }
      catch (Exception e) {
        try { foreach (var f in m.files) { string to = Rules.Inside(dir, f.path); if (before[f.path] == null) { if (File.Exists(to)) File.Delete(to); } else if (!File.Exists(to) || !File.ReadAllBytes(to).SequenceEqual(before[f.path])) Write(to, before[f.path]); } if (old == null) State.installs.Remove(next); else State.installs[State.installs.IndexOf(next)] = old; Save(); }
        catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { /* next.busy stays true, so the next start finishes the clean-up */ }
        throw Explain(e, dir);
      }
      // The new version is in. An old file that's in use stays on the list and goes with the next update or when the mod is turned off.
      foreach (var g in gone) try { Take(next, g, null); } catch (IOException) { } catch (UnauthorizedAccessException) { }
      CleanPackages();
    }
    static string Hash(byte[] b) { using (var s = new MemoryStream(b)) return Rules.Hash(s); }
    static Exception Explain(Exception e, string dir) { if (e is Problem) return e; if (e is UnauthorizedAccessException) return new Problem("Windows didn't let the app change files in " + dir + ". Your antivirus may be blocking it, or the folder is read-only. Nothing was changed.", e); if (e is IOException) return new Problem("A file in the game folder is in use or the disk is full. Close the game and try again. Nothing was changed.", e); return e; }

    /// <summary>Takes one of our files out and puts the original back. A file someone else has replaced since is left alone. Safe to repeat after a power cut at any point.</summary>
    void Take(Install i, Placed p, List<string> left) {
      string to = Rules.Inside(i.gameDir, p.path), original = Backup(i.gameDir, i.manifest.id, p.path); byte[] first = p.backup && File.Exists(original) ? File.ReadAllBytes(original) : null; bool restored = first != null;
      if (File.Exists(to)) {
        byte[] now = File.ReadAllBytes(to); string h = Hash(now);
        if (first != null && now.SequenceEqual(first)) { /* already back */ }
        else if (!p.keep && h != p.sha256 && h != p.before && !Marked(to, p.marker)) { if (left != null) left.Add(p.path); restored = false; }
        else { if (p.keep) Write(Kept(i.manifest.id, p.path), now); if (first != null) Write(to, first); else { File.SetAttributes(to, FileAttributes.Normal); File.Delete(to); } }
      } else if (first != null) Write(to, first);
      i.files.Remove(p); Save(); if (restored) File.Delete(original);
    }
    /// <summary>Takes a mod out of the game. Returns files that were left because something else had changed them.</summary>
    public List<string> TurnOff(string id) {
      var i = Get(id); var left = new List<string>(); if (i == null || (!i.on && !i.busy)) return left; NotRunning(i.manifest.game); MustFollow(i); if (!i.on && !i.busy) return left; var folders = i.files.Select(p => Path.GetDirectoryName(Rules.Inside(i.gameDir, p.path))).Distinct().ToList();
      try {
        i.busy = true; Save(); foreach (var p in i.files.ToList()) { Gone(Rules.Inside(i.gameDir, p.path) + ".mixtmp"); Take(i, p, left); }
        foreach (string l in i.manifest.leftovers ?? new List<string>()) Gone(Rules.Inside(i.gameDir, l));
        foreach (string d in folders) if (!SameDir(d, i.gameDir) && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        i.on = i.busy = false; i.files.Clear(); Save();
      } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem("Not everything could be removed, because a file is in use. Close the game and turn the mod off again.", e); }
      return left;
    }
    /// <summary>Turns the mod off and forgets it, including its settings.</summary>
    public List<string> Remove(string id) { var i = Get(id); if (i == null) return new List<string>(); var left = TurnOff(id); foreach (var f in i.manifest.files.Where(f => f.keep)) Gone(Kept(id, f.path)); State.installs.Remove(i); Save(); CleanPackages(); return left; }
    void CleanPackages() { try { string d = Path.Combine(Data, "packages"); if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.zip")) if (!State.installs.Any(i => Rules.Same(Package(i.manifest), f))) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    /// <summary>Finishes what was cut short, for example by a power cut: a half-installed mod is taken out again.</summary>
    public List<string> Recover() {
      var said = new List<string>();
      foreach (var i in State.installs.Where(i => i.busy).ToList()) try { var left = TurnOff(i.manifest.id); said.Add(i.manifest.name + " didn't finish last time, so it was turned off" + (left.Count == 0 ? " and your game is as it was." : ". " + string.Join(" and ", left) + " was changed by something else and is still in the game folder.") + " Turn it on again when you're ready."); } catch (Problem e) { said.Add(i.manifest.name + " didn't finish last time. " + e.Message); }
      foreach (var i in State.installs.ToList()) try { Follow(i); } catch (IOException) { } catch (UnauthorizedAccessException) { }
      return said;
    }

    /// <summary>Mods of ours that were copied into a game by hand, before this app. They are taken over with their settings.</summary>
    public bool FoundByHand(Manifest m) { if (Get(m.id) != null) return false; string dir = GameDir(m.game); return dir != null && m.files.Any(f => { string p = Rules.Inside(dir, f.path); try { return File.Exists(p) && Marked(p, f.marker); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }); }

    // ---- settings ----
    public string SettingsFile(Install i) { return i.on ? Rules.Inside(i.gameDir, i.manifest.settings.file) : Kept(i.manifest.id, i.manifest.settings.file); }
    public Dictionary<Field, string> Read(string id) { var i = Get(id); var r = new Dictionary<Field, string>(); if (i == null || i.manifest.settings == null) return r; try { Follow(i); } catch (IOException) { } string f = SettingsFile(i); Ini ini = File.Exists(f) ? Ini.Load(f) : new Ini(""); foreach (var x in i.manifest.settings.groups.SelectMany(g => g.fields)) r[x] = ini.Get(x.section, x.key) ?? x.@default ?? ""; return r; }
    public void Change(string id, Field x, string value) {
      var i = Get(id); if (i == null) return; value = Regex.Replace(value ?? "", @"[\x00-\x1f]", "").Trim(); if (x.max > 0 && value.Length > x.max) value = value.Substring(0, x.max);
      if (Encoding.Default.GetString(Encoding.Default.GetBytes(value)) != value) throw new Problem("The game can't show some of those letters. Try others.");
      if (i.on) MustFollow(i); string f = SettingsFile(i); try { Ini ini = File.Exists(f) ? Ini.Load(f) : new Ini(""); if (ini.Get(x.section, x.key) == value) return; ini.Set(x.section, x.key, value); Write(f, ini.Bytes()); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem("The setting couldn't be saved. If the game is open, close it and try again.", e); }
    }

    // ---- the app itself ----
    public bool AppUpdate { get { return Catalog != null && !Offline && Catalog.app != null && Rules.Newer(Catalog.app.version, AppVersion); } }
    /// <summary>Swaps this exe for the new one. Windows lets a running program be renamed, not overwritten.</summary>
    public async Task UpdateApp(string exe, IProgress<double> progress) {
      var a = Catalog.app; if (!Rules.Ver.IsMatch(a.version)) throw new Problem("The mod site sent something this app can't read. Try again later."); string fresh = Path.Combine(Data, "update", "MixutinWorkshop-" + a.version + ".exe"), old = exe + ".old"; await Download("/download/app/" + a.version, a, fresh, progress);
      try { File.Delete(old); File.Move(exe, old); try { File.Copy(fresh, exe); } catch { File.Delete(exe); File.Move(old, exe); throw; } File.Delete(fresh); }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem("The app couldn't replace itself in this folder. Download the new version from 0x11a.org instead.", e); }
    }
  }
}
