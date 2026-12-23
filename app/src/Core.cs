// Everything that isn't the window: finding games, downloading mods, and putting files in and out of a game folder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MixutinWorkshop {
  // ---- what the site sends (property names match the JSON) ----
  public class Catalog { public int format { get; set; } public Release app { get; set; } public List<ModEntry> mods { get; set; } /// <summary>Mods that need a newer app than 1.0. Each is read on its own, so one this version can't read never hides the others. Older apps don't look here.</summary>
    public List<object> newer { get; set; } }
  public class Release { public string version { get; set; } public string sha256 { get; set; } public long size { get; set; } public string notes { get; set; } public string released { get; set; } }
  public class ModEntry : Release { public Manifest manifest { get; set; } public string cover { get; set; } public int downloads { get; set; } }
  public class Options { public bool? motion { get; set; } public bool hole { get; set; } = true; public bool minimize { get; set; } public string last { get; set; } }
  public class Manifest {
    public int format { get; set; } public string id { get; set; } public string name { get; set; } public string version { get; set; } public string author { get; set; } public string summary { get; set; }
    public Game game { get; set; } public List<ModFile> files { get; set; } public List<string> leftovers { get; set; } public Settings settings { get; set; }
    /// <summary>What the mod needs first. Only in format 2, which older apps skip. made: files the mod writes in the game while you play. They're put aside while it's off.</summary>
    public Pack pack { get; set; } public List<string> made { get; set; } public bool saves { get; set; } public bool controllers { get; set; } public List<Tip> guide { get; set; }
    /// <summary>The same files in other strengths or styles. App 1.0 doesn't know this and installs the normal one, so format 1 may have it too.</summary>
    public Variants variants { get; set; }
  }
  public class Game { public string name { get; set; } public int steamAppId { get; set; } public string exe { get; set; } /// <summary>Set when the mod needs an older copy of the game, in its own folder.</summary>
    public Copy copy { get; set; } /// <summary>The version of the game the mod was made for, when another one deserves a word of warning.</summary>
    public string madeFor { get; set; } public string Called() { return copy != null ? copy.name : name; } }
  /// <summary>marker: text inside every version of our own file, so a copy that was put there by hand is recognised. keep: a settings file, which is saved when the mod is turned off.</summary>
  public class ModFile { public string path { get; set; } public string marker { get; set; } public bool keep { get; set; } }
  public class Settings { public string file { get; set; } public List<Group> groups { get; set; } }
  public class Group { public string title { get; set; } public string help { get; set; } /// <summary>True for what the app asks right after installing.</summary>
    public bool setup { get; set; } public List<Field> fields { get; set; } }
  public class Field { public string type { get; set; } public string section { get; set; } public string key { get; set; } public string label { get; set; } public string @default { get; set; } public int max { get; set; } public string color { get; set; } public List<string> options { get; set; } /// <summary>What to call each option, in the same order.</summary>
    public List<string> labels { get; set; } public Need need { get; set; } public string Label(string o) { int i = options == null ? -1 : options.IndexOf(o); return i < 0 || labels == null || i >= labels.Count ? o : labels[i]; } }

  // ---- what this PC remembers ----
  public class State { public List<Install> installs { get; set; } = new List<Install>(); public Dictionary<string, string> gameFolders { get; set; } = new Dictionary<string, string>(); public Options options { get; set; } = new Options(); /// <summary>Steps the player has finished or skipped: mod/step.</summary>
    public List<string> done { get; set; } = new List<string>(); }
  public class Install {
    public string gameDir { get; set; } public Manifest manifest { get; set; } public List<Placed> files { get; set; } = new List<Placed>();
    public bool on { get; set; } /// <summary>true while files are being moved. Still true at the next start means it was cut short.</summary>
    public bool busy { get; set; } /// <summary>Files that look like ones the mod makes, but were there first.</summary>
    public List<string> already { get; set; } /// <summary>Which of the mod's variants is in, or null for a mod without them.</summary>
    public string variant { get; set; } /// <summary>Folders the game had before the mod. They stay when they're empty.</summary>
    public List<string> folders { get; set; } /// <summary>Everything this install or an earlier version of it may have written while playing.</summary>
    public List<string> made { get; set; } /// <summary>Folders to look at when the mod goes, so that a cut-short clean-up can finish.</summary>
    public List<string> dirs { get; set; } /// <summary>True when the player had put the mod in by hand and the app took it over. Null when an older app installed it, which didn't note that.</summary>
    public bool? taken { get; set; } /// <summary>The hash of the package, so a damaged one is noticed. Null for installs by an older app.</summary>
    public string sha256 { get; set; }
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
    /// <summary>"folder/", a path, or a path with one * in its last part.</summary>
    public static bool SafePattern(string p) { if (string.IsNullOrEmpty(p) || p.StartsWith("-")) return false; string b = p.EndsWith("/") ? p.Substring(0, p.Length - 1) : p; int s = b.IndexOf('*'); return SafePath(b.Replace('*', 'x')) && (s < 0 || !p.EndsWith("/") && b.IndexOf('*', s + 1) < 0 && s > b.LastIndexOf('/')); }
    public static bool Match(string pattern, string path) { if (pattern.EndsWith("/")) return path.Length > pattern.Length && path.StartsWith(pattern, StringComparison.OrdinalIgnoreCase); int s = pattern.IndexOf('*'); if (s < 0) return Same(pattern, path); string a = pattern.Substring(0, s), b = pattern.Substring(s + 1); return path.Length >= a.Length + b.Length && path.StartsWith(a, StringComparison.OrdinalIgnoreCase) && path.EndsWith(b, StringComparison.OrdinalIgnoreCase) && path.IndexOf('/', a.Length) < 0; }
    /// <summary>What only format 2 may ask for. The game itself and the files that show its version can't be part of a mod.</summary>
    static bool CheckMore(Manifest m) {
      var c = m.game.copy; if (m.format == 1) return c == null && m.pack == null && m.made == null && !m.saves; if (m.format != 2) return false;
      Func<string, bool> theirs = x => Same(x, m.game.exe) || c != null && c.check.Any(k => Same(k.path, x));
      if (c != null && !(!string.IsNullOrWhiteSpace(c.name) && m.game.steamAppId > 0 && c.depot > 0 && Regex.IsMatch(c.manifest ?? "", @"\A\d{1,20}\z") && c.files > 0 && c.size > 0 && c.size < 1L << 40 && c.check != null && c.check.All(k => k != null && SafePath(k.path) && k.size > 0 && Sha.IsMatch(k.sha256 ?? "")) && c.check.Any(k => Same(k.path, m.game.exe)))) return false;
      if (m.pack != null && !m.pack.Ok()) return false; if (m.made != null && !m.made.All(p => SafePattern(p) && !p.EndsWith("/") && !theirs(p) && !Match(p, m.game.exe) && !m.files.Any(f => Match(p, f.path)) && (c == null || !c.check.Any(k => Match(p, k.path))))) return false;
      return !m.files.Any(f => theirs(f.path) || m.pack != null && m.pack.take.Any(p => Match(p, f.path))) && (m.leftovers == null || !m.leftovers.Any(theirs)) && (m.pack == null || !m.pack.take.Any(p => Match(p, m.game.exe) || c != null && c.check.Any(k => Match(p, k.path))));
    }
    public static void Check(Manifest m) {
      bool ok = m != null && m.id != null && Id.IsMatch(m.id) && m.version != null && Ver.IsMatch(m.version) && !string.IsNullOrWhiteSpace(m.name)
        && m.game != null && !string.IsNullOrWhiteSpace(m.game.name) && SafePath(m.game.exe) && m.files != null && m.files.Count > 0 && m.files.All(f => f != null && SafePath(f.path))
        && m.files.Select(f => f.path.ToLowerInvariant()).Distinct().Count() == m.files.Count && !m.files.Any(f => Same(f.path, m.game.exe))
        && (m.leftovers == null || m.leftovers.All(SafePath)) && (m.settings == null || (m.files.Any(f => f.keep && f.path == m.settings.file) && m.settings.groups != null && m.settings.groups.All(g => g != null && g.fields != null && g.fields.All(f => f != null && f.type != null && !string.IsNullOrEmpty(f.section) && !string.IsNullOrEmpty(f.key) && f.label != null && (f.need == null || f.need.section != null && f.need.key != null))))) && (m.guide == null || m.guide.All(t => t != null && t.title != null && t.text != null)) && (m.variants == null || m.variants.Ok() && m.files.Any(f => !f.keep)) && (m.game.madeFor == null || Regex.IsMatch(m.game.madeFor, @"\A\d{1,6}(\.\d{1,6}){1,3}\z")) && CheckMore(m);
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
    static List<string> Libraries() { string root = Root(); var l = new List<string>(); if (root == null) return l; l.Add(root); string list = Path.Combine(root, @"steamapps\libraryfolders.vdf"); if (File.Exists(list)) l.AddRange(Values(File.ReadAllText(list), "path")); return l.Distinct(StringComparer.OrdinalIgnoreCase).ToList(); }
    static List<string> Try(Func<List<string>> f) { try { return f(); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } return new List<string>(); }
    /// <summary>Where Steam puts what its console downloads.</summary>
    public static List<string> CopyFolders(Game g) { return Try(() => Libraries().Select(l => Path.Combine(l, @"steamapps\content\app_" + g.steamAppId, "depot_" + g.copy.depot)).ToList()); }
    /// <summary>The folders of the game as Steam installs it, also when it's only partly there.</summary>
    public static List<string> Normal(Game g) { return Try(() => Libraries().Select(l => { string acf = Path.Combine(l, @"steamapps\appmanifest_" + g.steamAppId + ".acf"), n = File.Exists(acf) ? Values(File.ReadAllText(acf), "installdir").FirstOrDefault() : null; return string.IsNullOrEmpty(n) ? null : Path.Combine(l, @"steamapps\common", n); }).Where(d => d != null).ToList()); }
    /// <summary>The game's own artwork, already on this PC because Steam shows it in the library.</summary>
    public static string Art(Game g, string file) {
      try { string root = Root(); if (root == null) return null; string dir = Path.Combine(root, @"appcache\librarycache", g.steamAppId.ToString()); return !Directory.Exists(dir) ? null : Directory.GetFiles(dir, file, SearchOption.AllDirectories).FirstOrDefault(); }
      catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; }
    }
  }

  /// <summary>Reads and changes values in an .ini file and leaves everything else in it alone.</summary>
  public class Ini {
    readonly List<string> lines; public Ini(string text) { lines = text.Replace("\r\n", "\n").Split('\n').ToList(); if (lines.Count > 0 && lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1); }
    Encoding code = Encoding.Default; /// <summary>Whether the file can hold these letters.</summary>
    public bool Fits(string value) { return code.GetString(code.GetBytes(value)) == value; }
    public static Ini Load(string file) { return Load(File.ReadAllBytes(file)); }
    /// <summary>Windows' own code page, or UTF-8 when the player saved it so. It's written back the same way.</summary>
    public static Ini Load(byte[] b) {
      bool bom = b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF; Encoding c = Encoding.Default; if (bom) c = new UTF8Encoding(true); else if (b.Any(x => x > 127)) try { new UTF8Encoding(false, true).GetString(b); c = new UTF8Encoding(false); } catch (DecoderFallbackException) { }
      return new Ini(bom ? c.GetString(b, 3, b.Length - 3) : c.GetString(b)) { code = c };
    }
    static string Section(string l) { l = l.Trim(); int e = l.IndexOf(']'); return l.StartsWith("[") && e > 0 ? l.Substring(1, e - 1).Trim() : null; }
    static string Key(string l) { int e = l.IndexOf('='); return e < 1 || l.TrimStart().StartsWith(";") ? null : l.Substring(0, e).Trim(); }
    int Find(string section, string key, out int end) { string s = null; end = -1; for (int i = 0; i < lines.Count; i++) { string h = Section(lines[i]); if (h != null) { s = h; if (Rules.Same(s, section)) end = i + 1; continue; } if (s == null || !Rules.Same(s, section)) continue; if (lines[i].Trim() != "") end = i + 1; if (Rules.Same(Key(lines[i]) ?? "", key)) return i; } return -1; }
    public string Get(string section, string key) { int e, i = Find(section, key, out e); return i < 0 ? null : lines[i].Substring(lines[i].IndexOf('=') + 1).Trim(); }
    public void Set(string section, string key, string value) { int e, i = Find(section, key, out e); string l = key + "=" + value; if (i >= 0) lines[i] = l; else if (e >= 0) lines.Insert(e, l); else { lines.Add("[" + section + "]"); lines.Add(l); } }
    /// <summary>Puts the values of an older file into this one.</summary>
    public void Take(Ini old) { if (old.code is UTF8Encoding) code = old.code; string s = null; foreach (string l in old.lines) { string h = Section(l); if (h != null) { s = h; continue; } string k = Key(l); if (s != null && k != null) Set(s, k, old.Get(s, k)); } }
    /// <summary>True when every value of the other file is here too.</summary>
    public bool Has(Ini other) { string s = null; foreach (string l in other.lines) { string h = Section(l); if (h != null) { s = h; continue; } string k = Key(l); if (s != null && k != null && Get(s, k) != other.Get(s, k)) return false; } return true; }
    public override string ToString() { return string.Join("\r\n", lines) + "\r\n"; }
    public byte[] Bytes() { return code.GetPreamble().Concat(code.GetBytes(ToString())).ToArray(); }
  }

  public partial class Manager {
    public readonly string Data, Server; public State State = new State(); public Catalog Catalog; readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8 << 20 };
    static readonly HttpClient http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(60) };
    public const string AppVersion = AppInfo.Version;

    /// <summary>The site's address, only written here.</summary>
    public const string Site = "0x11a.org";
    public Manager(string data = null, string server = null) {
      Data = data ?? Environment.GetEnvironmentVariable("MIXUTIN_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MixutinWorkshop");
      Server = (server ?? Environment.GetEnvironmentVariable("MIXUTIN_SERVER") ?? "https://" + Site).TrimEnd('/'); Directory.CreateDirectory(Data);
      if (!http.DefaultRequestHeaders.Contains("User-Agent")) http.DefaultRequestHeaders.Add("User-Agent", "MixutinWorkshop/" + AppVersion);
      string f = StateFile; if (!File.Exists(f) && !File.Exists(f + ".bak")) return;
      foreach (string x in new[] { f, f + ".bak" }) try { if (!File.Exists(x)) continue; var s = json.Deserialize<State>(File.ReadAllText(x)); if (s == null || s.installs == null || s.installs.Any(i => i == null || i.manifest == null || i.files == null || i.gameDir == null)) continue; if (s.gameFolders == null) s.gameFolders = new Dictionary<string, string>(); if (s.options == null) s.options = new Options(); if (s.done == null) s.done = new List<string>(); State = s; return; } catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is IOException) { }
      throw new Problem("The list of installed mods can't be read (" + f + "). Nothing was changed. Ask for help on GitHub and keep that file.");
    }
    string StateFile { get { return Path.Combine(Data, "state.json"); } }
    string Package(Manifest m) { return Path.Combine(Data, "packages", m.id + "-" + m.version + ".zip"); }
    string Kept(string id, string path) { return Rules.Inside(Path.Combine(Data, "saved", id), path); }
    string Backup(string dir, string id, string path) { using (var s = new MemoryStream(Encoding.UTF8.GetBytes(Path.GetFullPath(dir).TrimEnd('\\').ToLowerInvariant()))) return Rules.Inside(Path.Combine(Data, "originals", Rules.Hash(s).Substring(0, 12), id), path); }
    /// <summary>Replaces a file in one step. The new contents are on the disk before the old ones go, so a power cut leaves one or the other.</summary>
    static void Write(string file, byte[] b, string spare = null) {
      Directory.CreateDirectory(Path.GetDirectoryName(file)); string t = file + ".mixtmp", old = spare ?? file + ".mixold"; Disk.Touch(file);
      try { using (var s = new FileStream(t, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.WriteThrough)) { s.Write(b, 0, b.Length); s.Flush(true); } Disk.Touch(file); if (File.Exists(file)) { File.SetAttributes(file, FileAttributes.Normal); try { File.Replace(t, file, old, true); } catch { if (!File.Exists(file) && File.Exists(old)) File.Move(old, file); throw; } if (spare == null) try { File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { } } else File.Move(t, file); Disk.Touch(file); } catch { Disk.Touch(t); try { File.Delete(t); } catch (IOException) { } throw; }
    }
    /// <summary>Cleans up after a replacement that was cut short. The old file comes back if the new one wasn't in place yet.</summary>
    static void Mend(string file) { string old = file + ".mixold"; if (File.Exists(old)) { if (File.Exists(file)) Gone(old); else { Disk.Touch(file); File.Move(old, file); } } Gone(file + ".mixtmp"); }
    static void Mend(string dir, List<string> made) { foreach (string p in made) { int s = p.LastIndexOf('/'); string sub = s < 0 ? "" : p.Substring(0, s + 1); var d = new DirectoryInfo(Rules.Inside(dir, sub + "x")).Parent; if (d.Exists) foreach (string f in d.GetFiles().Select(f => f.Name).Where(n => n.EndsWith(".mixtmp") || n.EndsWith(".mixold")).Select(n => n.Substring(0, n.Length - 7)).Distinct().ToList()) if (Rules.Match(p, sub + f)) Mend(Path.Combine(d.FullName, f)); } }
    static readonly List<string> None = new List<string>(); static List<string> Both(IEnumerable<string> a, IEnumerable<string> b) { return (a ?? None).Union(b ?? None, StringComparer.OrdinalIgnoreCase).ToList(); } static bool Any(List<string> patterns, string path) { return patterns.Any(p => Rules.Match(p, path)); }
    static void Gone(string file) { if (!File.Exists(file)) return; Disk.Touch(file); File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); }
    void Save() { Write(StateFile, Encoding.UTF8.GetBytes(json.Serialize(State)), StateFile + ".bak"); }

    // ---- the site ----
    /// <summary>Gets the list from the site. Without a connection the last list stays.</summary>
    public async Task LoadCatalog() {
      string text; Checked = DateTime.UtcNow;
      try { using (var stop = new System.Threading.CancellationTokenSource(10000)) using (var r = await http.GetAsync(Server + "/api/catalog", stop.Token)) { r.EnsureSuccessStatusCode(); text = await r.Content.ReadAsStringAsync(); } }
      catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException) { Offline = true; if (Catalog != null || LoadSaved()) return; throw new Problem("Can't reach the mod site. Check your internet connection and try again.", e); }
      var c = Parse(text); if (c == null) throw new Problem("The mod site sent something this app can't read. Get the newest app from " + Site + ".");
      Catalog = c; Offline = false; Write(Path.Combine(Data, "catalog.json"), Encoding.UTF8.GetBytes(text));
    }
    /// <summary>Shows the list from last time, so the app opens without waiting for the internet.</summary>
    public bool LoadSaved() { string f = Path.Combine(Data, "catalog.json"); try { if (File.Exists(f)) Catalog = Parse(File.ReadAllText(f)); } catch (IOException) { } return Catalog != null; }
    Catalog Parse(string text) {
      Catalog c; try { c = json.Deserialize<Catalog>(text); } catch (Exception) { return null; } if (c == null || c.format != 1 || c.mods == null) return null;
      foreach (object x in c.newer ?? new List<object>()) try { var e = json.ConvertToType<ModEntry>(x); if (e != null && e.manifest != null && c.mods.All(o => o == null || o.manifest == null || o.manifest.id != e.manifest.id)) c.mods.Add(e); } catch (Exception e) when (e is InvalidOperationException || e is ArgumentException || e is FormatException || e is OverflowException) { } c.newer = null;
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
    /// <summary>What tells one game on this PC from another. An older copy is a game of its own.</summary>
    public static string Key(Game g) { return g.steamAppId + "/" + g.exe + (g.copy == null ? "" : "/" + g.copy.depot); }
    public string GameDir(Game g) { string d; if (State.gameFolders.TryGetValue(Key(g), out d) && File.Exists(Path.Combine(d, g.exe)) && (g.copy == null || !IsNormal(g, d))) return d; return g.copy == null ? Steam.Find(g) : Steam.CopyFolders(g).FirstOrDefault(x => File.Exists(Path.Combine(x, g.exe)) && !IsNormal(g, x)); }
    public void SetGameDir(Game g, string dir) {
      if (!File.Exists(Path.Combine(dir, g.exe))) throw new Problem("That folder doesn't have " + g.exe + " in it. Pick the folder where the game is installed.");
      if (g.copy != null) { if (IsNormal(g, dir)) throw new Problem("That's your normal game, which stays as it is. Choose the folder with the older copy."); var k = g.copy.check.First(x => Rules.Same(x.path, g.exe)); var e = new FileInfo(Path.Combine(dir, g.exe)); if (e.Length != k.size || HashOnce(e) != k.sha256) throw new Problem("That's another version of the game. This mod needs " + g.copy.name + "."); }
      if (State.installs.Any(i => i.on && Key(i.manifest.game) == Key(g) && !SameDir(i.gameDir, dir) && HasGame(i))) throw new Problem("Turn this game's mods off first, then change the folder.");
      State.gameFolders[Key(g)] = Path.GetFullPath(dir); Save(); foreach (var i in State.installs.Where(i => Key(i.manifest.game) == Key(g)).ToList()) Follow(i, true);
    }
    static bool HasGame(Install i) { return File.Exists(Path.Combine(i.gameDir, i.manifest.game.exe)); }
    /// <summary>When a game has been moved, moves our record and the kept originals along. False when the game can't be found, or when
    /// only another copy, without the mod, was found; then only the person can say which one counts.</summary>
    public bool Follow(Install i, bool chosen = false) {
      if (!(i.on || i.busy) || HasGame(i)) return true; string to = GameDir(i.manifest.game); if (to == null) return false; string id = i.manifest.id;
      if (!i.files.Any(p => File.Exists(Rules.Inside(to, p.path)))) { // another copy of the game, without the mod
        if (!chosen) return false;
        foreach (var p in i.files.Where(p => p.keep)) { string mine = Rules.Inside(i.gameDir, p.path); if (File.Exists(mine)) Lay(id, p.path, File.ReadAllBytes(mine)); }
        foreach (string p in Personal(i.manifest, i.made).Where(p => !i.files.Any(f => Rules.Same(f.path, p)))) { string mine = Rules.Inside(i.gameDir, p); if (File.Exists(mine)) Lay(id, p, File.ReadAllBytes(mine)); }
        i.gameDir = to; i.on = i.busy = false; i.files.Clear(); Save(); return true; // the originals of the old copy stay in our folder
      }
      string a = Path.GetDirectoryName(Backup(i.gameDir, id, "x")), b = Path.GetDirectoryName(Backup(to, id, "x"));
      if (Directory.Exists(a)) { Disk.Touch(a); if (Directory.Exists(b)) Directory.Move(b, Spare(b)); Disk.Touch(a); Directory.CreateDirectory(Path.GetDirectoryName(b)); Directory.Move(a, b); }
      i.gameDir = to; Save(); return true;
    }
    static string Spare(string path) { string n = path + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss"); for (int k = 1; File.Exists(n) || Directory.Exists(n); k++) n = path + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + k; return n; }
    /// <summary>An older copy is the player's to delete. When its files are gone but its drive is there, there's nothing left to look after.</summary>
    static bool Deleted(Install i) { return i.manifest.game.copy != null && !HasGame(i) && Directory.Exists(Path.GetPathRoot(i.gameDir)); }
    void MustFollow(Install i) { if (!Follow(i)) throw new Problem("Can't find " + i.manifest.game.Called() + " where it was (" + i.gameDir + "). Connect the drive it's on, or choose its new folder. The mod is still in the game."); }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int id); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder name, ref int size);
    static string ExeOf(int id) { IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return null; try { var b = new StringBuilder(1024); int n = b.Capacity; return QueryFullProcessImageNameW(h, 0, b, ref n) ? b.ToString() : null; } finally { CloseHandle(h); } }
    /// <summary>True when the game, or anything else from its folder, is running. An older copy may be changed while the normal game runs, because they share no files.</summary>
    public static bool Running(Game g, string dir) {
      string name = Path.GetFileNameWithoutExtension(g.exe), root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
      int me = Process.GetCurrentProcess().Id; foreach (var p in Process.GetProcesses()) using (p) { if (p.Id == me) continue; string exe = ExeOf(p.Id); if (exe != null && exe.StartsWith(root, StringComparison.OrdinalIgnoreCase) || Rules.Same(p.ProcessName, name) && (g.copy == null || exe == null)) return true; } return false;
    }
    static void NotRunning(Game g, string dir) { if (Running(g, dir)) throw new Problem("Close " + g.Called() + " first, then try again."); }
    static bool SameDir(string a, string b) { return Rules.Same(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\')); }
    public void Play(Game g) {
      string dir = GameDir(g); if (dir == null) throw new Problem("Can't find " + g.Called() + " on this PC.");
      if (g.copy != null) { // Steam would start the normal game, so this starts the copy itself and tells it which game it is, like play.cmd
        if (Process.GetProcessesByName("steam").Length == 0) throw new Problem("Steam isn't open. Start Steam and sign in, then press Play again."); if (Running(g, dir)) throw new Problem("The game is already running.");
        var s = new ProcessStartInfo(Path.Combine(dir, g.exe)) { WorkingDirectory = dir, UseShellExecute = false }; s.EnvironmentVariables["SteamAppId"] = s.EnvironmentVariables["SteamGameId"] = g.steamAppId.ToString(); Process.Start(s).Dispose(); return;
      }
      string steam = Steam.Find(g);
      if (steam != null && SameDir(steam, dir)) Process.Start(new ProcessStartInfo("steam://rungameid/" + g.steamAppId) { UseShellExecute = true });
      else Process.Start(new ProcessStartInfo(Path.Combine(dir, g.exe)) { WorkingDirectory = dir, UseShellExecute = true });
    }

    // ---- mods ----
    public Install Get(string id) { return State.installs.FirstOrDefault(i => i.manifest.id == id); }

    /// <summary>Installs a mod from the site, or updates it. Your settings are carried over.</summary>
    public async Task Add(ModEntry m, bool replaceForeign = false, IProgress<double> progress = null) {
      if (m.manifest.game.copy != null) await Task.Run(() => Settle(m.manifest)); string dir = GameDir(m.manifest.game); if (dir == null) throw new Problem("Can't find " + m.manifest.game.Called() + " on this PC. " + (m.manifest.game.copy == null ? "Choose its folder first." : "Do the first step again."));
      NotRunning(m.manifest.game, dir); if (m.manifest.pack != null && !HasPack(m.manifest.pack)) throw new Problem("The files from " + m.manifest.pack.name + " are missing. Get them first."); string zip = Package(m.manifest);
      if (!File.Exists(zip) || Rules.Hash(zip) != m.sha256) await Download("/download/" + m.manifest.id + "/" + m.version, m, zip, progress);
      await Task.Run(() => Put(zip, dir, replaceForeign, m.manifest.pack == null ? null : progress));
    }
    public void TurnOn(string id, bool replaceForeign = false, IProgress<double> progress = null) { var i = Get(id); if (i == null) throw new Problem("That mod isn't installed."); Settle(i.manifest); Whole(i); string dir = GameDir(i.manifest.game) ?? i.gameDir; Put(Package(i.manifest), dir, replaceForeign, progress); }

    static readonly Encoding Latin = Encoding.GetEncoding(28591);
    static bool Marked(string file, string marker) { return !string.IsNullOrEmpty(marker) && new FileInfo(file).Length < 64 << 20 && Latin.GetString(File.ReadAllBytes(file)).Contains(marker); }

    /// <summary>Puts a package's files into the game folder. Either everything is in place afterwards or everything is as it was.</summary>
    public void Put(string zip, string dir, bool replaceForeign, IProgress<double> progress = null, string variant = null) {
      Manifest m; var data = new Dictionary<string, Func<byte[]>>(StringComparer.OrdinalIgnoreCase); var hash = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      if (!File.Exists(zip)) throw new Problem("The mod's files are missing from this PC. Try again, and the app downloads them.");
      try {
        using (var z = ZipFile.OpenRead(zip)) {
          Func<string, byte[]> read = n => { var e = z.GetEntry(n); if (e == null) throw new Problem("The mod's package isn't complete: " + n + " is missing."); if (e.Length > 1L << 30) throw new Problem("The mod's package is too big."); using (var s = e.Open()) using (var o = new MemoryStream()) { s.CopyTo(o); return o.ToArray(); } };
          m = json.Deserialize<Manifest>(Encoding.UTF8.GetString(read("mod.json"))); Rules.Check(m); variant = m.variants == null ? null : m.variants.Has(variant) ? variant : InGame(m, dir) ?? (Get(m.id) != null && m.variants.Has(Get(m.id).variant) ? Get(m.id).variant : m.variants.@default);
          foreach (var f in m.files) { byte[] b = read((variant == null || f.keep || variant == m.variants.@default ? "files/" : "variants/" + variant + "/") + f.path); data[f.path] = () => b; hash[f.path] = Hash(b); }
        }
      } catch (InvalidDataException e) { throw new Problem("The mod's package is damaged. Try again, and the app downloads it once more.", e); }
      NotRunning(m.game, dir); if (!File.Exists(Path.Combine(dir, m.game.exe))) throw new Problem("Can't find " + m.game.exe + " in " + dir + ".");
      var files = m.files.ToList(); long room = 0;
      if (m.pack != null) { // files from another mod, checked again and read one by one, because they can be large
        string from = PackDir(m.pack); var all = Directory.Exists(from) ? Contents(m.pack, from) : null; if (all == null) throw new Problem("The files from " + m.pack.name + " are missing or damaged. Get them again.");
        foreach (var x in all) { string source = Rules.Inside(from, x.Key), want = x.Value; files.Add(new ModFile { path = x.Key }); hash[x.Key] = want; data[x.Key] = () => { byte[] b = File.ReadAllBytes(source); if (Hash(b) != want) throw new IOException("changed while reading"); return b; }; if (!File.Exists(Rules.Inside(dir, x.Key))) room += new FileInfo(source).Length; }
      }
      var patterns = m.made ?? None; if (m.game.copy != null) MustBeCopy(m, dir, files.Select(f => f.path).Concat(patterns).Concat(m.leftovers ?? None)); if (room > 0) Disk.Room(dir, room);
      foreach (var o in State.installs.Where(o => o.on && o.manifest.id != m.id && SameDir(o.gameDir, dir))) if (o.files.Any(a => hash.ContainsKey(a.path))) throw new Problem(m.name + " and " + o.manifest.name + " use the same files, so only one can be on. Turn " + o.manifest.name + " off first.");
      var old = Get(m.id); if (old != null && !Deleted(old)) MustFollow(old); if (old != null && old.on && !SameDir(old.gameDir, dir)) { TurnOff(m.id); old = Get(m.id); }

      foreach (var f in files) { Mend(Rules.Inside(dir, f.path)); if (f.keep) Mend(Kept(m.id, f.path)); }

      // Decide what happens to each file before touching anything.
      var earned = new List<string>(); // what the mod wrote while playing and a new version replaces: a copy stays
      bool on = old != null && old.on; var oldMade = on ? old.made ?? old.manifest.made ?? None : None; patterns = Both(patterns, oldMade); Mend(dir, patterns);
      var next = new Install { gameDir = dir, manifest = m, on = true, busy = true, variant = variant }; var foreign = new List<string>(); var before = new Dictionary<string, byte[]>(); var skip = new HashSet<string>(); var save = new HashSet<string>(); var had = (old != null && old.on ? old.files : new List<Placed>()).GroupBy(x => x.path, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
      bool byHand = ByHand(m, dir); next.taken = byHand && !on ? true : old != null ? old.taken : false; next.sha256 = old != null && old.manifest.version == m.version ? old.sha256 : Rules.Hash(zip); var players = new List<string>(); // the player's own, which the app couldn't get back
      foreach (var f in files) {
        string to = Rules.Inside(dir, f.path), kept = Kept(m.id, f.path); bool there = File.Exists(to); Placed was; had.TryGetValue(f.path, out was);
        string now = there ? Rules.Hash(to) : null;
        bool ours = there && (f.keep ? was != null || byHand && !on : now == hash[f.path] || (was != null && (now == was.sha256 || now == was.before)) || Marked(to, f.marker));
        if (there && !ours && on && was == null && old.already != null && Any(oldMade, f.path) && !old.already.Contains(f.path, StringComparer.OrdinalIgnoreCase)) { ours = true; if (now != hash[f.path]) earned.Add(f.path); } // the mod wrote it before, and now brings it
        bool same = ours && was == null && !byHand && !on && !f.keep && !Marked(to, f.marker) || ours && on && was == null && !f.keep && now == hash[f.path] && !Marked(to, f.marker) && (!Any(oldMade, f.path) || old.already != null && old.already.Contains(f.path, StringComparer.OrdinalIgnoreCase)); // the player had the very same file
        if (there && ours && !earned.Contains(f.path) && (f.keep ? was == null : now != hash[f.path] && (was == null || now != was.sha256 && now != was.before))) players.Add(f.path);
        var p = new Placed { path = f.path, keep = f.keep, marker = f.marker, backup = was != null && was.backup, before = there && ours ? now : null };
        if (f.keep) { var ini = Ini.Load(data[f.path]()); if (ours) ini.Take(Ini.Load(to)); else if (File.Exists(kept)) ini.Take(Ini.Load(kept)); byte[] b = ini.Bytes(); data[f.path] = () => b; hash[f.path] = Hash(b); }
        p.sha256 = hash[f.path]; if (there && !ours) { foreign.Add(f.path); save.Add(f.path); p.backup = true; } if (same) { save.Add(f.path); p.backup = true; }
        if (there && now == p.sha256) skip.Add(f.path); else before[f.path] = there ? File.ReadAllBytes(to) : null;
        next.files.Add(p);
      }
      if (!on) players.AddRange(Personal(m, null).Where(p => !files.Any(f => Rules.Same(f.path, p)) && File.Exists(Rules.Inside(dir, p))));
      if (foreign.Count > 0 && !replaceForeign) throw new ForeignFiles(foreign.Count > 3 ? foreign.Take(2).Concat(new[] { (foreign.Count - 2) + " more files" }) : foreign);
      if (patterns.Count > 0) {
        next.made = patterns; var now = Made(dir, patterns, next.files); if (!on) next.already = byHand ? null : now; // null: nobody knows what was there before a mod put in by hand
        else { var known = old.already ?? (oldMade.Count == 0 ? new List<string>() : null); next.already = known == null ? null : Both(known, now.Where(p => !Any(oldMade, p) && !had.ContainsKey(p))); }
      }
      var parents = files.Select(f => f.path).Concat(patterns).Concat(m.leftovers ?? None).SelectMany(Parents).Distinct(StringComparer.OrdinalIgnoreCase).Where(d => Directory.Exists(Rules.Inside(dir, d))).ToList();
      if (on && old.folders != null) { var mine = had.Keys.Concat(oldMade).Concat(old.manifest.leftovers ?? None).SelectMany(Parents).ToList(); next.folders = Both(old.folders, parents.Where(d => !mine.Contains(d, StringComparer.OrdinalIgnoreCase))); } else if (on || byHand) { var own = files.Select(f => f.path.Substring(0, Math.Max(0, f.path.LastIndexOf('/')))).ToList(); next.folders = parents.Where(d => !own.Contains(d, StringComparer.OrdinalIgnoreCase)).ToList(); } else next.folders = parents;
      var gone = had.Values.Where(x => !hash.ContainsKey(x.path)).ToList();

      next.files.AddRange(gone); // listed until they are out, so a cut-short update still knows about them
      NotRunning(m.game, dir); // checking large files takes a while, and the game may have been started meanwhile
      foreach (string p in earned.Concat(players)) CopyOf(m.id, p, File.ReadAllBytes(Rules.Inside(dir, p))); if (byHand && !on) foreach (var f in m.files.Where(f => f.keep && File.Exists(Kept(m.id, f.path)))) CopyOf(m.id, f.path, File.ReadAllBytes(Kept(m.id, f.path))); // the ones from before, which the hand-made ones replace
      foreach (string p in save) { string o = Backup(dir, m.id, p); byte[] b; if (!before.TryGetValue(p, out b)) b = File.ReadAllBytes(Rules.Inside(dir, p)); if (File.Exists(o) && !File.ReadAllBytes(o).SequenceEqual(b)) { Disk.Touch(o); File.Move(o, Spare(o)); } Write(o, b); }
      int at = old == null ? -1 : State.installs.IndexOf(old); if (at < 0) State.installs.Add(next); else State.installs[at] = next; Save(); var wrote = new List<string>(); var returned = new List<string>();
      try { foreach (var f in files) if (!skip.Contains(f.path)) { byte[] b = data[f.path](); wrote.Add(f.path); Write(Rules.Inside(dir, f.path), b); if (progress != null && wrote.Count % 8 == 0) progress.Report((double)wrote.Count / before.Count); } if (next.made != null) Return(m.id, next.made, dir, returned); next.busy = false; Save(); }
      catch (Exception e) {
        next.busy = true; try { foreach (string f in returned) Gone(Rules.Inside(dir, f)); foreach (string f in wrote) { string to = Rules.Inside(dir, f); if (before[f] == null) Gone(to); else if (!File.Exists(to) || !File.ReadAllBytes(to).SequenceEqual(before[f])) Write(to, before[f]); } Tidy(dir, wrote.Where(f => before[f] == null).Concat(returned), parents); if (old == null) State.installs.Remove(next); else State.installs[State.installs.IndexOf(next)] = old; Save(); }
        catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { /* next.busy stays true, so the next start finishes the clean-up */ }
        throw Explain(e, dir);
      }
      // The new version is in. An old file that's in use stays on the list and goes with the next update or when the mod is turned off.
      Forget(m.id, returned); foreach (var f in m.files.Where(f => f.keep)) try { string k = Kept(m.id, f.path); if (!File.Exists(k)) continue; if (!Ini.Load(Rules.Inside(dir, f.path)).Has(Ini.Load(k))) CopyOf(m.id, f.path, File.ReadAllBytes(k)); Gone(k); } catch (IOException) { } catch (UnauthorizedAccessException) { }
      foreach (var g in gone) try { Take(next, g, null); } catch (IOException) { } catch (UnauthorizedAccessException) { }
      if (gone.Count > 0) Save(); CleanPackages(); CleanPacks();
    }
    /// <summary>Files in the game that the mod wrote while playing, leaving out the ones the mod brought.</summary>
    static List<string> Made(string dir, List<string> made, IEnumerable<Placed> placed) {
      var ours = new HashSet<string>(placed.Select(p => p.path), StringComparer.OrdinalIgnoreCase); var l = new List<string>();
      foreach (string p in made) { int s = p.LastIndexOf('/'); string sub = s < 0 ? "" : p.Substring(0, s + 1); var d = new DirectoryInfo(Rules.Inside(dir, sub + "x")).Parent; if (!d.Exists) continue; foreach (var f in d.GetFiles()) if (Rules.Match(p, sub + f.Name) && Rules.SafePath(sub + f.Name) && !ours.Contains(sub + f.Name) && !l.Contains(sub + f.Name, StringComparer.OrdinalIgnoreCase)) l.Add(sub + f.Name); } return l;
    }
    /// <summary>Puts back what the mod wrote before it was turned off. What doesn't fit now stays saved.</summary>
    void Return(string id, List<string> made, string dir, List<string> returned) { string root = Path.Combine(Data, "saved", id); if (!Directory.Exists(root)) return; Mend(root, made); foreach (string p in Made(root, made, new List<Placed>())) try { string to = Rules.Inside(dir, p); if (File.Exists(to)) continue; returned.Add(p); Write(to, File.ReadAllBytes(Kept(id, p))); } catch (IOException) { returned.Remove(p); } catch (UnauthorizedAccessException) { returned.Remove(p); } }
    /// <summary>Drops our copies of what is safely back in the game.</summary>
    void Forget(string id, List<string> returned) { foreach (string p in returned) try { Gone(Kept(id, p)); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (returned.Count > 0) Tidy(Path.Combine(Data, "saved", id), returned); }
    /// <summary>Removes the folders of these files when they are empty now.</summary>
    static void Tidy(string dir, IEnumerable<string> paths, List<string> keep = null) { foreach (string d in paths.SelectMany(Parents).Where(x => keep == null || !keep.Contains(x, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(x => x.Length)) try { var i = new DirectoryInfo(Path.Combine(dir, d.Replace('/', '\\'))); if (i.Exists && (i.Attributes & FileAttributes.ReparsePoint) == 0 && !i.EnumerateFileSystemInfos().Any()) i.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    static string Hash(byte[] b) { using (var s = new MemoryStream(b)) return Rules.Hash(s); }
    static Exception Explain(Exception e, string dir) { if (e is Problem) return e; if (e is UnauthorizedAccessException) return new Problem("Windows didn't let the app change files in " + dir + ". Your antivirus may be blocking it, or the folder is read-only. Nothing was changed.", e); if (e is IOException) return new Problem("A file in the game folder is in use or the disk is full. Close the game and try again. Nothing was changed.", e); return e; }

    /// <summary>Takes one of our files out and puts the original back. A file someone else has replaced since is left alone. Safe to repeat after a power cut at any point.</summary>
    void Take(Install i, Placed p, List<string> left) {
      string to = Rules.Inside(i.gameDir, p.path), original = Backup(i.gameDir, i.manifest.id, p.path); byte[] first = p.backup && File.Exists(original) ? File.ReadAllBytes(original) : null; bool restored = first != null;
      if (File.Exists(to)) {
        byte[] now = File.ReadAllBytes(to); string h = Hash(now);
        if (first != null && now.SequenceEqual(first)) { /* already back */ }
        else if (!p.keep && h != p.sha256 && h != p.before && !Marked(to, p.marker)) { if (left != null) left.Add(p.path); restored = false; }
        else { if (p.keep) Lay(i.manifest.id, p.path, now); else if (h != p.sha256 && (h != p.before || i.taken == null)) CopyOf(i.manifest.id, p.path, now); // a newer or self-built one of ours
           if (first != null) Write(to, first); else Gone(to); }
      } else if (first != null) Write(to, first);
      bool stays = i.already != null && File.Exists(to) && !i.already.Contains(p.path, StringComparer.OrdinalIgnoreCase); if (stays) i.already.Add(p.path); // not ours any more, so a repeated clean-up mustn't take it for something the mod wrote
      i.files.Remove(p); if (p.backup || p.keep || stays) Save(); if (restored) Gone(original); // without an original, doing it twice is harmless, so hundreds of files don't each need a save
    }
    /// <summary>Takes a mod out of the game. Returns files that were left because something else had changed them.</summary>
    public List<string> TurnOff(string id) {
      var i = Get(id); var left = new List<string>(); if (i == null || (!i.on && !i.busy)) return left; bool deleted = Deleted(i) && !Follow(i); if (!deleted) MustFollow(i); if (!i.on && !i.busy) return left; NotRunning(i.manifest.game, i.gameDir); var paths = i.files.Select(p => p.path).ToList(); var patterns = i.made ?? i.manifest.made ?? None; var extra = i.manifest.leftovers ?? None;
      if (i.manifest.game.copy != null && Directory.Exists(i.gameDir)) { if (HasGame(i) && IsNormal(i.manifest.game, i.gameDir)) throw new Problem("That's your normal game now, not the older copy, so nothing was changed. If one of the two folders is a link to the other, undo that and try again."); NoLinks(i.gameDir, paths.Concat(patterns).Concat(extra)); }
      if (deleted && !Directory.Exists(i.gameDir)) { i.on = i.busy = false; i.files.Clear(); Save(); return left; }
      try {
        i.busy = true; i.dirs = Both(i.dirs, paths.Concat(patterns).Concat(extra).SelectMany(Parents)); Save(); foreach (string p in paths) Mend(Rules.Inside(i.gameDir, p)); Mend(i.gameDir, patterns); var made = Made(i.gameDir, patterns, i.files).Except(i.already ?? None, StringComparer.OrdinalIgnoreCase).ToList();
        if (i.already == null) { var unsure = made.Where(p => !patterns.Any(q => Rules.Same(p, q))).ToList(); left.AddRange(unsure); made = made.Except(unsure).ToList(); } // put in by hand, or an older app lost the note: what was there first isn't known, so nothing is guessed
        foreach (string p in made) { string f = Rules.Inside(i.gameDir, p); Lay(id, p, File.ReadAllBytes(f)); Gone(f); } // Remove deletes the copies at the very end, so one that fails loses nothing
        foreach (var p in i.files.ToList()) Take(i, p, left);
        foreach (string l in i.manifest.leftovers ?? new List<string>()) Gone(Rules.Inside(i.gameDir, l));
        Tidy(i.gameDir, i.dirs.Select(d => d + "/x"), i.folders);
        i.on = i.busy = false; i.files.Clear(); i.already = i.folders = i.made = i.dirs = null; Save();
      } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem("Not everything could be removed, because a file is in use. Close the game and turn the mod off again.", e); }
      return left;
    }
    /// <summary>Turns the mod off and forgets it. It never deletes the last copy of a file that didn't come with the mod: those go to the copies.</summary>
    public List<string> Remove(string id) {
      var i = Get(id); if (i == null) return new List<string>(); personal = Personal(i.manifest, i.made); List<string> left;
      try {
        if (i.on || i.busy) { Follow(i); foreach (string p in personal.Where(p => (i.already ?? None).Contains(p, StringComparer.OrdinalIgnoreCase))) { string f = Rules.Inside(i.gameDir, p); if (File.Exists(f)) CopyOf(id, p, File.ReadAllBytes(f)); } } // stays in the game, but another mod or version may change it
        left = TurnOff(id); Rescue(i);
      } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem(i.manifest.name + " isn't removed yet, because your settings, progress and other files couldn't be copied. Make sure the disk isn't full and try again.", e); }
      State.installs.Remove(i); State.done.RemoveAll(d => d.StartsWith(id + "/")); Save(); CleanPackages(); if (i.manifest.pack != null && !State.installs.Any(x => x.manifest.pack != null && x.manifest.pack.sha256 == i.manifest.pack.sha256)) { Wipe(PackDir(i.manifest.pack)); Wipe(PackDir(i.manifest.pack) + "-download"); } return left; }
    void CleanPackages() { try { string d = Path.Combine(Data, "packages"); if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.zip")) if (!State.installs.Any(i => Rules.Same(Package(i.manifest), f))) File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    /// <summary>Finishes what was cut short, for example by a power cut: a half-installed mod is taken out again.</summary>
    public List<string> Recover() {
      var said = new List<string>(); foreach (var i in State.installs) { Reread(i); if (i.manifest.settings != null) try { Mend(SettingsFile(i)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
      foreach (var i in State.installs.Where(i => i.busy && i.taken == true && i.dirs == null && !Deleted(i)).ToList()) try { Finish(i); said.Add(i.manifest.name + " was cut short while it was being put in place. It's finished now."); } catch (Exception e) when (e is Problem || e is IOException || e is UnauthorizedAccessException) { said.Add(i.manifest.name + " isn't completely in place yet, and nothing was taken out. " + (e is Problem ? e.Message : "Some of its files are in use.") + " The app goes on with it the next time it starts."); }
      foreach (var i in State.installs.Where(i => i.busy && !(i.taken == true && i.dirs == null && !Deleted(i))).ToList()) try { var left = TurnOff(i.manifest.id); said.Add(i.manifest.name + " didn't finish last time, so it was turned off" + (left.Count == 0 ? i.taken != false ? ". Your settings and progress are kept." : " and your game is as it was." : ". " + string.Join(" and ", left) + " was changed by something else and is still in the game folder.") + " Turn it on again when you're ready."); } catch (Problem e) { said.Add(i.manifest.name + " didn't finish last time. " + e.Message); }
      foreach (var i in State.installs.ToList()) try { Follow(i); } catch (IOException) { } catch (UnauthorizedAccessException) { }
      return said;
    }

    /// <summary>Mods of ours that were copied into a game by hand, before this app. They are taken over with their settings.</summary>
    public bool FoundByHand(Manifest m) { if (Get(m.id) != null) return false; string dir = GameDir(m.game); try { return dir != null && ByHand(m, dir); } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }

    // ---- settings ----
    /// <summary>In the game while the mod is on. After an Off that stopped halfway it's in our folder already, and the one in the game is the player's own.</summary>
    public string SettingsFile(Install i) { return i.on && i.files.Any(p => Rules.Same(p.path, i.manifest.settings.file)) ? Rules.Inside(i.gameDir, i.manifest.settings.file) : Kept(i.manifest.id, i.manifest.settings.file); }
    public Dictionary<Field, string> Read(string id) { var i = Get(id); var r = new Dictionary<Field, string>(); if (i == null || i.manifest.settings == null) return r; try { Follow(i); } catch (IOException) { } string f = SettingsFile(i); Ini ini = File.Exists(f) ? Ini.Load(f) : new Ini(""); foreach (var x in i.manifest.settings.groups.SelectMany(g => g.fields)) r[x] = ini.Get(x.section, x.key) ?? x.@default ?? ""; return r; }
    public void Change(string id, Field x, string value) {
      var i = Get(id); if (i == null) return; value = Regex.Replace(value ?? "", @"[\x00-\x1f]", "").Trim(); if (x.max > 0 && value.Length > x.max) value = value.Substring(0, x.max);
      if (i.on) MustFollow(i); string f = SettingsFile(i); try { if (!File.Exists(f)) Mend(f); Ini ini = File.Exists(f) ? Ini.Load(f) : new Ini(""); if (!ini.Fits(value)) throw new Problem("The game can't show some of those letters. Try others."); if (ini.Get(x.section, x.key) == value) return; ini.Set(x.section, x.key, value); Write(f, ini.Bytes()); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem("The setting couldn't be saved. If the game is open, close it and try again.", e); }
    }

    // ---- the app itself ----
    public bool AppUpdate { get { return Catalog != null && !Offline && Catalog.app != null && Rules.Newer(Catalog.app.version, AppVersion); } }
    /// <summary>Swaps this exe for the new one. Windows lets a running program be renamed, not overwritten.</summary>
    public async Task UpdateApp(string exe, IProgress<double> progress) {
      var a = Catalog.app; if (!Rules.Ver.IsMatch(a.version)) throw new Problem("The mod site sent something this app can't read. Try again later."); string fresh = Path.Combine(Data, "update", "MixutinWorkshop-" + a.version + ".exe"), old = exe + ".old"; await Download("/download/app/" + a.version, a, fresh, progress);
      try { File.Delete(old); File.Move(exe, old); try { File.Copy(fresh, exe); } catch { File.Delete(exe); File.Move(old, exe); throw; } File.Delete(fresh); }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Problem("The app couldn't replace itself in this folder. Download the new version from " + Site + " instead.", e); }
    }
  }
}
