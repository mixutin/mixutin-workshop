// What a mod may need before it can be installed: an older copy of the game, files from another mod, a copy of the saves and controllers.
// A mod's manifest only describes these. It can't make the app run anything: the app has these few jobs and no others.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MixutinWorkshop {
  /// <summary>An older version of the game, which the player downloads with their own Steam account into a folder of its own. files and size: everything in it. check: files that show it's the right version.</summary>
  public class Copy { public string name { get; set; } public int depot { get; set; } public string manifest { get; set; } public int files { get; set; } public long size { get; set; } public List<Check> check { get; set; } }
  public class Check { public string path { get; set; } public long size { get; set; } public string sha256 { get; set; } }
  /// <summary>Files from another mod's own release page on GitHub. take: "folder/", a path, or a path with one * in its last part. files, room and contents: how many come out, their size, and one hash over all of them.</summary>
  public class Pack { public string name { get; set; } public string by { get; set; } public string url { get; set; } public string sha256 { get; set; } public long size { get; set; } public List<string> take { get; set; } public int files { get; set; } public long room { get; set; } public string contents { get; set; }
    static readonly Regex Url = new Regex(@"\Ahttps://github\.com/([A-Za-z0-9_.-]{1,100}/[A-Za-z0-9_.-]{1,100})/releases/download/([A-Za-z0-9_.-]{1,100})/([A-Za-z0-9_-][A-Za-z0-9_.-]{0,100})\z");
    public bool Ok() { return !string.IsNullOrWhiteSpace(name) && Url.IsMatch(url ?? "") && !url.Contains("/../") && Rules.Sha.IsMatch(sha256 ?? "") && Rules.Sha.IsMatch(contents ?? "") && size > 0 && size <= 1L << 32 && room > 0 && room <= 1L << 32 && files > 0 && files <= 10000 && take != null && take.Count > 0 && take.All(Rules.SafePattern); }
    public string Page() { var m = Url.Match(url); return "https://github.com/" + m.Groups[1].Value + "/releases/tag/" + m.Groups[2].Value; } public string File() { return Url.Match(url).Groups[3].Value; }
    /// <summary>A file at the top of the archive, by which an unpacked folder is recognised.</summary>
    public string Probe() { return take.FirstOrDefault(t => t.IndexOf('/') < 0 && t.IndexOf('*') < 0); } }
  public class Tip { public string title { get; set; } public string text { get; set; } }
  /// <summary>One choice for the whole mod, such as how strong it is. Each option has its own copy of the files.</summary>
  public class Variants { public string title { get; set; } public string help { get; set; } public string @default { get; set; } public List<Variant> options { get; set; }
    public bool Has(string id) { return id != null && options.Any(o => o.id == id); } public Variant Of(string id) { return options.FirstOrDefault(o => o.id == id) ?? options.First(o => o.id == @default); }
    public bool Ok() { return !string.IsNullOrWhiteSpace(title) && options != null && options.Count > 1 && options.All(o => o != null && Rules.Id.IsMatch(o.id ?? "") && !string.IsNullOrWhiteSpace(o.label)) && options.Select(o => o.id).Distinct().Count() == options.Count && Has(@default); } }
  /// <summary>marker: text that only this variant's files have, so the one that's already in a game is recognised.</summary>
  public class Variant { public string id { get; set; } public string label { get; set; } public string text { get; set; } public string marker { get; set; } }
  /// <summary>Shows a setting only when a number in another one is at least this high.</summary>
  public class Need { public string section { get; set; } public string key { get; set; } public int min { get; set; } }

  public enum CopyAt { None, Loading, Broken, Wrong, Ready }
  public class CopyLook { public CopyAt at; public string dir, say = ""; public long have; }
  /// <summary>Windows couldn't open the archive. The player can unpack it with another program.</summary>
  public class CantOpen : Problem { public CantOpen(string file) : base("Windows couldn't open " + file + ". Unpack it with a program such as 7-Zip, then choose the unpacked files.") { } }

  public static class Disk {
    /// <summary>Free bytes where a folder is or will be, or -1 when Windows doesn't say. Tests replace it.</summary>
    public static Func<string, long> Free = dir => { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))).AvailableFreeSpace; } catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException) { return -1; } };
    public static string Drive(string dir) { return Path.GetPathRoot(Path.GetFullPath(dir)).TrimEnd('\\'); }
    public static string Size(long b) { return b >= 1000000000 ? (b / 1e9).ToString(b >= 10000000000 ? "0" : "0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB" : Math.Max(1, (long)Math.Round(b / 1e6)) + " MB"; }
    public static void Room(string dir, long need) { long free = Free(dir); if (free >= 0 && free < need + (50 << 20)) throw new Problem("There isn't enough space on " + Drive(dir) + ". This needs " + Size(need + (50 << 20)) + ", and " + Size(free) + " is free. Make some room, then try again."); }
    /// <summary>Every file under a folder with its path inside it. Links to other places are not followed.</summary>
    /// <summary>Called before each change on the disk. The tests stop the app here, as a power cut would.</summary>
    public static Action<string> Touch = f => { };
    public static IEnumerable<KeyValuePair<string, FileInfo>> Files(string dir) {
      var todo = new Stack<KeyValuePair<string, DirectoryInfo>>(); todo.Push(new KeyValuePair<string, DirectoryInfo>("", new DirectoryInfo(dir)));
      while (todo.Count > 0) { var d = todo.Pop(); if (!d.Value.Exists) continue; foreach (var x in d.Value.EnumerateFileSystemInfos()) { var sub = x as DirectoryInfo; if (sub == null) yield return new KeyValuePair<string, FileInfo>(d.Key + x.Name, (FileInfo)x); else if ((x.Attributes & FileAttributes.ReparsePoint) == 0) todo.Push(new KeyValuePair<string, DirectoryInfo>(d.Key + x.Name + "/", sub)); } }
    }
    [StructLayout(LayoutKind.Sequential)] struct Info { public uint attributes; public long made, read, written; public uint volume, sizeHigh, sizeLow, links, idHigh, idLow; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle h, out Info i);
    /// <summary>True when two paths lead to the same file, also through a link.</summary>
    public static bool Same(string a, string b) {
      try { using (var x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { Info i, j; return GetFileInformationByHandle(x.SafeFileHandle, out i) && GetFileInformationByHandle(y.SafeFileHandle, out j) && i.volume == j.volume && i.idHigh == j.idHigh && i.idLow == j.idLow; } }
      catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
  }

  /// <summary>Reads what Steam wrote about a download from its console. Steam itself is never asked or changed.</summary>
  static class SteamLog {
    public class Said { public bool started, complete; public string manifest, failed; public DateTime when; }
    public static Said Last(int depot) {
      try {
        string root = Steam.Root(); string f = root == null ? null : Path.Combine(root, @"logs\console_log.txt"); if (f == null || !File.Exists(f)) return null; string text;
        using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { s.Seek(-Math.Min(s.Length, 4 << 20), SeekOrigin.End); using (var r = new StreamReader(s, Encoding.UTF8)) text = r.ReadToEnd(); }
        Said last = null; bool mine = false; string d = depot.ToString();
        foreach (Match m in Regex.Matches(text, @"^\[(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\] (Downloading depot (?<n>\d+) \(|Depot download complete : ""[^""\r\n]*?depot_(?<n>\d+)"" \(manifest (?<m>\d+)\)|Depot download failed ?:? ?(?<why>[^\r\n]*))", RegexOptions.Multiline)) {
          DateTime t; DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t);
          if (m.Groups["why"].Success) { if (mine || last == null) last = new Said { failed = Regex.Replace(m.Groups["why"].Value, @"[^\x20-\x7e]", "").Trim(' ', '.', ')'), when = t }; mine = false; continue; } // Steam doesn't say which depot failed
          bool here = m.Groups["n"].Value == d; if (m.Groups["m"].Success) { if (here) { last = new Said { complete = true, manifest = m.Groups["m"].Value, when = t }; mine = false; } } else { mine = here; if (here) last = new Said { started = true, when = t }; }
        }
        return last;
      } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; }
    }
  }

  public partial class Manager {
    // ---- an older copy of the game ----
    /// <summary>What you type in Steam's console. Only made from checked numbers.</summary>
    public static string Command(Game g) { return "download_depot " + g.steamAppId + " " + g.copy.depot + " " + g.copy.manifest; }
    static readonly Dictionary<string, string> hashes = new Dictionary<string, string>();
    /// <summary>The hash of a big file, worked out once for as long as the file stays the same.</summary>
    static string HashOnce(FileInfo f) { string key = f.FullName.ToLowerInvariant() + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks, h; lock (hashes) if (hashes.TryGetValue(key, out h)) return h; h = Rules.Hash(f.FullName); lock (hashes) hashes[key] = h; return h; }

    /// <summary>Where the older copy is and how far it has come. Reads large files the first time, so not for the window's own thread.</summary>
    public CopyLook LookForCopy(Manifest m) {
      var g = m.game; string set; CopyLook mine = null; if (State.gameFolders.TryGetValue(Key(g), out set) && File.Exists(Path.Combine(set, g.exe)) && !IsNormal(g, set)) { mine = LookAt(m, set); if (mine.at == CopyAt.Ready || InUse(g)) return mine; } // a chosen folder that isn't complete doesn't hide one that is
      var said = SteamLog.Last(g.copy.depot); CopyLook best = null; foreach (string dir in Steam.CopyFolders(g)) { if (!Directory.Exists(dir) || mine != null && SameDir(dir, set) || File.Exists(Path.Combine(dir, g.exe)) && IsNormal(g, dir)) continue; var x = LookAt(m, dir); if (x.at == CopyAt.Ready) return x; if (best == null || x.have > best.have) best = x; }
      if (best != null && (mine == null || best.at == CopyAt.Loading || best.have > mine.have)) return best; bool fresh = said != null && DateTime.Now - said.when < TimeSpan.FromMinutes(5);
      if (fresh && said.started && best == null && (mine == null || !Steam.CopyFolders(g).Any(x => SameDir(x, set)))) return new CopyLook { at = CopyAt.Loading, say = "Steam is getting ready." };
      return mine ?? best ?? new CopyLook { at = CopyAt.None, say = fresh && said.failed != null ? Failed(said) : "" };
    }
    bool InUse(Game g) { return State.installs.Any(i => (i.on || i.busy) && Key(i.manifest.game) == Key(g)); }
    /// <summary>Before installing: uses the complete copy that was found, also when another folder was chosen before. Settings and progress of a mod put in there by hand come along.</summary>
    void Settle(Manifest m) { var g = m.game; if (g.copy == null || InUse(g)) return; string now = GameDir(g); var x = LookForCopy(m); if (x.at == CopyAt.Ready && (now == null || !SameDir(x.dir, now))) { if (now != null && Get(m.id) == null && ByHand(m, now)) foreach (string p in Personal(m, null)) { string f = Rules.Inside(now, p); if (File.Exists(f)) { byte[] b = File.ReadAllBytes(f); CopyOf(m.id, p, b); Lay(m.id, p, b); } } State.gameFolders[Key(g)] = Path.GetFullPath(x.dir); Save(); } }
    /// <summary>How much room getting the copy and the mod takes on Steam's drive. The other mod's files only count twice when our own folder is on that drive too and they aren't here yet.</summary>
    public long Needs(Manifest m, CopyLook l, string steam) { var c = m.game.copy; long n = Math.Max(0, c.size - (l != null && l.at == CopyAt.Broken ? l.have : 0)); if (m.pack == null) return n; n += m.pack.room; return HasPack(m.pack) || !Rules.Same(Disk.Drive(steam), Disk.Drive(Data)) ? n : n + m.pack.size + m.pack.room; }
    static string Failed(SteamLog.Said s) { return "Steam couldn't download it" + (s.failed == "" ? "" : ": " + (s.failed.Length > 120 ? s.failed.Substring(0, 120) : s.failed)) + ". Check that you're signed in to the account that owns the game, then try again."; }
    /// <summary>How long a folder must have been still before it counts as finished, when Steam's own notes don't say.</summary>
    public static TimeSpan Quiet = TimeSpan.FromSeconds(20);
    CopyLook LookAt(Manifest m, string dir) {
      var g = m.game; var c = g.copy; var r = new CopyLook { dir = dir }; int n = 0; DateTime newest = DateTime.MinValue; bool steams = Steam.CopyFolders(g).Any(x => SameDir(x, dir)); var said = steams ? SteamLog.Last(c.depot) : null;
      try {
        foreach (var f in Disk.Files(dir)) { if (f.Key.EndsWith(".mixtmp") || f.Key.EndsWith(".mixold") || m.files.Any(x => Rules.Same(x.path, f.Key)) || m.pack != null && m.pack.take.Any(p => Rules.Match(p, f.Key)) || (m.made ?? new List<string>()).Concat(m.leftovers ?? new List<string>()).Any(p => Rules.Match(p, f.Key))) continue; n++; r.have += f.Value.Length; if (f.Value.LastWriteTimeUtc > newest) newest = f.Value.LastWriteTimeUtc; }
        bool all = n >= c.files && r.have >= c.size, still = DateTime.UtcNow - newest > Quiet;
        if (said != null && said.started) { r.at = CopyAt.Loading; r.say = DateTime.UtcNow - newest > TimeSpan.FromMinutes(3) && DateTime.Now - said.when > TimeSpan.FromMinutes(3) ? "Nothing new has come in for a few minutes. If Steam was closed, do this step again. Steam then carries on or starts over." : ""; return r; }
        if (said != null && said.complete && said.manifest != c.manifest) { r.at = CopyAt.Wrong; r.say = "Steam downloaded another version into this folder. Do this step again, with the command below."; return r; }
        if ((said == null || !said.complete) && !still) { r.at = CopyAt.Loading; return r; }
        var exe = new FileInfo(Path.Combine(dir, g.exe)); var want = c.check.First(x => Rules.Same(x.path, g.exe));
        if (exe.Exists && (exe.Length != want.size || HashOnce(exe) != want.sha256)) { r.at = CopyAt.Wrong; r.say = "This is another version of the game, so the mod can't run in it. Get the right one with the command below."; return r; }
        if (!all) { r.at = CopyAt.Broken; r.say = said != null && said.failed != null ? Failed(said) : "The download stopped before it was finished. Do this step again."; return r; }
        foreach (var x in c.check) { var f = new FileInfo(Rules.Inside(dir, x.path)); if (!f.Exists || f.Length != x.size || HashOnce(f) != x.sha256) { r.at = CopyAt.Broken; r.say = x.path + " is damaged or missing. Do this step again, and Steam downloads it once more."; return r; } }
        r.at = CopyAt.Ready; return r;
      } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { r.at = CopyAt.Loading; r.say = "Some files are still in use. This usually passes by itself."; return r; }
    }
    /// <summary>True for the game you normally play. A mod for an older copy must never end up there.</summary>
    static bool IsNormal(Game g, string dir) { return Steam.Normal(g).Any(n => SameDir(n, dir) || Path.GetFullPath(dir).StartsWith(Path.GetFullPath(n).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(n, g.exe)) && Disk.Same(Path.Combine(n, g.exe), Path.Combine(dir, g.exe))); }
    void MustBeCopy(Manifest m, string dir, IEnumerable<string> paths) {
      if (IsNormal(m.game, dir)) throw new Problem("That's your normal game, and " + m.name + " never changes it. It needs the older copy.");
      var x = LookAt(m, dir); if (x.at != CopyAt.Ready) throw new Problem(x.at == CopyAt.Loading ? "The older copy of the game isn't finished yet. Wait for Steam, then try again." : x.say);
      NoLinks(dir, paths);
    }
    /// <summary>A folder in the older copy may lead to the normal game, for example to save space. Nothing is changed through one.</summary>
    static void NoLinks(string dir, IEnumerable<string> paths) {
      foreach (string d in paths.SelectMany(p => Parents(p)).Distinct(StringComparer.OrdinalIgnoreCase)) { var i = new DirectoryInfo(Path.Combine(dir, d.Replace('/', '\\'))); if (i.Exists && (i.Attributes & FileAttributes.ReparsePoint) != 0) throw new Problem("The folder " + d + " in the older copy leads somewhere else, so nothing was changed. Put a real folder there, or delete the older copy, and try again."); }
    }
    static IEnumerable<string> Parents(string path) { for (int i = path.LastIndexOf('/'); i > 0; i = path.LastIndexOf('/', i - 1)) yield return path.Substring(0, i); }

    // ---- files from another mod ----
    string PackDir(Pack p) { return Path.Combine(Data, "packs", p.sha256.Substring(0, 16)); }
    /// <summary>The archive the app downloaded, kept only until it's unpacked.</summary>
    public string PackFile(Pack p) { return Path.Combine(PackDir(p) + "-download", p.File()); }
    public bool HasPack(Pack p) { try { string d = PackDir(p); return Directory.Exists(d) && Disk.Files(d).Count() == p.files; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } }
    /// <summary>Windows' own unpacker. It reads .rar files too on Windows 11 and up-to-date Windows 10.</summary>
    public static string Tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
    static string Address(string url) { string test = Environment.GetEnvironmentVariable("MIXUTIN_GITHUB"); return string.IsNullOrEmpty(test) ? url : test.TrimEnd('/') + url.Substring("https://github.com".Length); }
    static bool Trusted(Uri from, Uri to) { return to.Scheme == from.Scheme && to.Port == from.Port && to.UserInfo == "" && (to.Host == from.Host || from.Host == "github.com" && to.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)); }

    /// <summary>Downloads the other mod's archive from its own page, checks it and takes out only what's needed. A download that was cut short goes on where it was.</summary>
    public async Task GetPack(Pack p, IProgress<double> progress = null) {
      if (HasPack(p)) return; string file = PackFile(p), part = file + ".part"; long at = File.Exists(part) ? new FileInfo(part).Length : 0; if (at > p.size) { File.Delete(part); at = 0; }
      if (!File.Exists(file)) {
        Disk.Room(Data, p.size - at + p.room); Directory.CreateDirectory(Path.GetDirectoryName(file)); Downloading = true;
        try { if (at < p.size) await FetchPack(p, part, at, progress); if (new FileInfo(part).Length != p.size || await Task.Run(() => Rules.Hash(part)) != p.sha256) { File.Delete(part); throw new Problem("The download of " + p.name + " isn't the file this mod was made for, so it was thrown away. Try again. If it keeps happening, tell us on GitHub."); } File.Move(part, file); }
        catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException || e is IOException) { long free = Disk.Free(Data); throw new Problem(free >= 0 && free < 100 << 20 ? "The disk is full. Make some room, then try again. The download goes on where it stopped." : "The download didn't finish. Check your internet connection and try again. It goes on where it stopped.", e); }
        finally { Downloading = false; }
      }
      await Task.Run(() => { if (new FileInfo(file).Length != p.size || Rules.Hash(file) != p.sha256) { File.Delete(file); throw new Problem("The downloaded file was damaged, so it was thrown away. Try again."); } Unpack(p, file); Wipe(PackDir(p) + "-download"); });
    }
    async Task FetchPack(Pack p, string part, long at, IProgress<double> progress) {
      Uri u = new Uri(Address(p.url)), first = u;
      for (int hop = 0; ; hop++) {
        var ask = new HttpRequestMessage(HttpMethod.Get, u); if (at > 0) ask.Headers.Range = new RangeHeaderValue(at, null);
        using (var r = await http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead)) {
          int code = (int)r.StatusCode; if (code >= 300 && code < 400 && r.Headers.Location != null && hop < 5) { var to = new Uri(u, r.Headers.Location); if (!Trusted(first, to)) throw new Problem("GitHub sent the download to an address this app doesn't know, so it was stopped."); u = to; continue; }
          if (code == 416) { File.Delete(part); throw new HttpRequestException("range"); } if (code == 404) throw new Problem(p.name + " isn't at its old address any more. If you have the file, choose it instead."); r.EnsureSuccessStatusCode();
          bool more = r.StatusCode == HttpStatusCode.PartialContent && r.Content.Headers.ContentRange != null && r.Content.Headers.ContentRange.From == at; if (!more) at = 0;
          using (var i = await r.Content.ReadAsStreamAsync()) using (var o = new FileStream(part, more ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None)) { var b = new byte[1 << 17]; double told = -1; while (true) {
            var read = i.ReadAsync(b, 0, b.Length); if (await Task.WhenAny(read, Task.Delay(Patience)) != read) { var _ = read.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted); throw new HttpRequestException("stalled"); }
            int n = await read; if (n == 0) break; at += n; if (at > p.size) break; await o.WriteAsync(b, 0, n); double now = (double)at / p.size; if (progress != null && now - told > .002) progress.Report(told = now); } }
          if (at > p.size) File.Delete(part); else if (at < p.size) throw new HttpRequestException("short"); return;
        }
      }
    }

    /// <summary>Uses a file the player already has: the archive, or a file in the folder it was unpacked to.</summary>
    public void TakePack(Manifest m, string file) {
      var p = m.pack; if (p.Probe() != null && Rules.Same(Path.GetFileName(file), p.Probe())) { FromFolder(m, Path.GetDirectoryName(file)); return; }
      var f = new FileInfo(file); if (!f.Exists) throw new Problem("That file isn't there any more."); if (f.Length != p.size || Rules.Hash(file) != p.sha256) throw new Problem("That isn't the right file, or its download was cut short. Choose " + p.File() + " (" + Disk.Size(p.size) + ") from the page of " + p.name + ".");
      Unpack(p, file); Wipe(PackDir(p) + "-download");
    }
    /// <summary>True when the files are already in the older copy, because someone put them there by hand.</summary>
    public string PackByHand(Manifest m) { string d = GameDir(m.game); return d != null && m.pack.Probe() != null && File.Exists(Path.Combine(d, m.pack.Probe())) ? Path.Combine(d, m.pack.Probe()) : null; }
    void FromFolder(Manifest m, string dir) {
      var p = m.pack; Disk.Room(Data, p.room); string to = Stage(p); var made = (m.made ?? new List<string>()).Where(x => x.IndexOf('*') < 0).ToList();
      try {
        int n = 0; long sum = 0; foreach (var f in Disk.Files(dir).Where(f => p.take.Any(t => Rules.Match(t, f.Key)) && !made.Any(t => Rules.Match(t, f.Key)))) { if (!Rules.SafePath(f.Key) || (f.Value.Attributes & FileAttributes.ReparsePoint) != 0 || ++n > p.files || (sum += f.Value.Length) > p.room) break; string o = Rules.Inside(to, f.Key); Directory.CreateDirectory(Path.GetDirectoryName(o)); File.Copy(f.Value.FullName, o); File.SetAttributes(o, FileAttributes.Normal); }
        Keep(p, to, "Some files in that folder are missing or have been changed. Unpack " + p.File() + " again into an empty folder and choose the file there.");
      } finally { Wipe(to); }
    }
    string Stage(Pack p) { string d = PackDir(p) + ".new"; Wipe(d); Directory.CreateDirectory(d); return d; }
    void Unpack(Pack p, string file) {
      Disk.Room(Data, p.room); string to = Stage(p), list = PackDir(p) + ".txt", packs = Path.GetDirectoryName(to), link = PackDir(p) + ".arc", name = file;
      try {
        // tar can't read letters outside Windows' own code page, so our folder is where it runs, and everything in there has a plain name.
        if (file.StartsWith(packs + "\\", StringComparison.OrdinalIgnoreCase)) name = file.Substring(packs.Length + 1); else if (file.Any(c => c > 126)) { Gone(link); if ((File.GetAttributes(file) & FileAttributes.ReadOnly) != 0 || !CreateHardLinkW(link, file, IntPtr.Zero)) { Disk.Room(Data, p.room + p.size); File.Copy(file, link); File.SetAttributes(link, FileAttributes.Normal); } name = Path.GetFileName(link); }
        string said; if (!File.Exists(Tar) || Tool("-tf \"" + name + "\"", packs, out said) != 0) throw new CantOpen(p.File());
        // Only names the mod asks for, and only plain ones. Everything else in the archive stays in it.
        var want = said.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l != "" && !l.EndsWith("/") && p.take.Any(t => Rules.Match(t, l.Replace('\\', '/')))).ToList();
        if (want.Any(l => !Rules.SafePath(l) || l.StartsWith("-")) || want.Distinct(StringComparer.OrdinalIgnoreCase).Count() != want.Count) throw new Problem(p.File() + " has a file with a name that isn't allowed, so nothing was taken from it.");
        want = want.Where(l => !want.Any(o => o.StartsWith(l + "/", StringComparison.OrdinalIgnoreCase))).ToList(); // some archives list folders like files
        File.WriteAllText(list, string.Join("\n", want) + "\n", new UTF8Encoding(false)); if (Tool("-xf \"" + name + "\" -C \"" + Path.GetFileName(to) + "\" -T \"" + Path.GetFileName(list) + "\"", packs, out said) != 0) throw new CantOpen(p.File());
        Keep(p, to, "What came out of " + p.File() + " isn't what this mod was made for, so it was thrown away. Try again.");
      } finally { Wipe(to); foreach (string x in new[] { list, link }) try { File.Delete(x); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
    /// <summary>Runs Windows' tar.exe, the only other program the app uses for this.</summary>
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool CreateHardLinkW(string link, string file, IntPtr none);
    static int Tool(string arguments, string where, out string said) {
      using (var t = Process.Start(new ProcessStartInfo(Tar, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = where })) {
        var err = t.StandardError.ReadToEndAsync(); var all = t.StandardOutput.ReadToEndAsync(); if (!t.WaitForExit(600000)) { try { t.Kill(); } catch (InvalidOperationException) { } throw new Problem("Unpacking took too long, so it was stopped. Try again."); }
        t.WaitForExit(); said = all.Result; var _ = err.Result; return t.ExitCode;
      }
    }
    void Keep(Pack p, string stage, string wrong) { if (Contents(p, stage) == null) throw new Problem(wrong); string to = PackDir(p); Wipe(to); Directory.Move(stage, to); }
    /// <summary>The hash of every file, or null when they aren't exactly the promised ones.</summary>
    static Dictionary<string, string> Contents(Pack p, string dir) {
      var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var f in Disk.Files(dir)) { if ((f.Value.Attributes & FileAttributes.ReparsePoint) != 0 || !Rules.SafePath(f.Key) || !p.take.Any(t => Rules.Match(t, f.Key)) || r.Count >= p.files) return null; r[f.Key] = Rules.Hash(f.Value.FullName); }
      if (r.Count != p.files) return null; string all = string.Concat(r.OrderBy(x => x.Key.ToLowerInvariant(), StringComparer.Ordinal).Select(x => x.Key.ToLowerInvariant() + "\0" + x.Value + "\n")); return Hash(Encoding.UTF8.GetBytes(all)) == p.contents ? r : null;
    }
    // ---- variants ----
    /// <summary>The variant whose files are in the game now, also when they were put there by hand. Null when there are none, or a mix.</summary>
    static string InGame(Manifest m, string dir) {
      var seen = new HashSet<string>(); foreach (var f in m.files.Where(f => !f.keep)) { string p = Rules.Inside(dir, f.path); if (!File.Exists(p) || !Marked(p, f.marker)) continue; foreach (var o in m.variants.options) if (Marked(p, o.marker)) seen.Add(o.id); }
      return seen.Count == 1 ? seen.First() : null;
    }
    /// <summary>Swaps the files for those of another variant. Like an install: all of them or none.</summary>
    public void Pick(string id, string variant) {
      var i = Get(id); if (i == null || i.manifest.variants == null || !i.manifest.variants.Has(variant) || i.variant == variant) return; if (!i.on) { i.variant = variant; Save(); return; }
      MustFollow(i); Whole(i); Put(Package(i.manifest), i.gameDir, false, null, variant);
    }
    /// <summary>An older app forgot what it didn't know, such as the guide and the variants. The package still has it.</summary>
    void Reread(Install i) {
      try { string zip = Package(i.manifest); if (!File.Exists(zip)) return; using (var z = ZipFile.OpenRead(zip)) { var e = z.GetEntry("mod.json"); if (e == null || e.Length > 1 << 20) return; using (var r = new StreamReader(e.Open())) { var m = json.Deserialize<Manifest>(r.ReadToEnd()); Rules.Check(m); if (m.id != i.manifest.id || m.version != i.manifest.version) return; i.manifest = m; if (m.variants != null && !m.variants.Has(i.variant)) i.variant = (i.on ? InGame(m, i.gameDir) : null) ?? m.variants.@default; } } }
      catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidOperationException || e is Problem) { }
    }
    /// <summary>The version of the game on this PC when the mod was made for another one, or null.</summary>
    public string OtherVersion(Manifest m) {
      if (m.game.madeFor == null) return null; string dir = GameDir(m.game); if (dir == null) return null; Version want; Func<int, int> n = x => Math.Max(0, x);
      try { var f = FileVersionInfo.GetVersionInfo(Path.Combine(dir, m.game.exe)); var have = new Version(f.FileMajorPart, f.FileMinorPart, f.FileBuildPart, f.FilePrivatePart); return Version.TryParse(m.game.madeFor, out want) && have.ToString() != "0.0.0.0" && have != new Version(want.Major, want.Minor, n(want.Build), n(want.Revision)) ? have.ToString() : null; } catch (IOException) { return null; }
    }
    static void Wipe(string dir) { Disk.Touch(dir); for (int i = 0; ; i++) try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { if (i == 4) return; System.Threading.Thread.Sleep(100); } }
    /// <summary>Throws away downloads that no installed or listed mod needs.</summary>
    void CleanPacks() {
      try { string d = Path.Combine(Data, "packs"); if (!Directory.Exists(d)) return; var need = State.installs.Select(i => i.manifest).Concat(Catalog == null ? new List<Manifest>() : Catalog.mods.Select(e => e.manifest)).Where(m => m.pack != null).Select(m => m.pack.sha256.Substring(0, 16)).ToList(); foreach (string x in Directory.GetDirectories(d)) if (!need.Any(n => Path.GetFileName(x).StartsWith(n))) Wipe(x); foreach (string x in Directory.GetFiles(d, "*.arc")) File.Delete(x); }
      catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    /// <summary>What still has to be done before a mod can be installed or switched on. Quick enough for the window.</summary>
    public bool Lacks(Manifest m) { return m.game.copy != null && GameDir(m.game) == null || m.pack != null && !HasPack(m.pack); }

    // ---- saves ----
    /// <summary>The folders where Steam keeps this game's saves, one for each account on this PC.</summary>
    static List<string> SaveFolders(Game g) { try { string u = Steam.Root(); u = u == null ? null : Path.Combine(u, "userdata"); return u == null || !Directory.Exists(u) ? new List<string>() : Directory.GetDirectories(u).Where(a => Regex.IsMatch(Path.GetFileName(a), @"\A\d+\z")).Select(a => Path.Combine(a, g.steamAppId.ToString())).Where(a => Directory.Exists(Path.Combine(a, "remote")) && Disk.Files(Path.Combine(a, "remote")).Any()).ToList(); } catch (IOException) { return new List<string>(); } catch (UnauthorizedAccessException) { return new List<string>(); } }
    public bool HasSaves(Game g) { return SaveFolders(g).Count > 0; }
    public string SaveCopies(Game g) { return Path.Combine(Data, "saves", g.steamAppId.ToString()); }
    /// <summary>When the newest copy was made, or null.</summary>
    public DateTime? SavesCopied(Game g) { DateTime? best = null; try { string d = SaveCopies(g); if (Directory.Exists(d)) foreach (string x in Directory.GetDirectories(d)) { DateTime t; if (DateTime.TryParseExact(Path.GetFileName(x), "yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t) && (best == null || t > best)) best = t; } } catch (IOException) { } catch (UnauthorizedAccessException) { } return best; }
    /// <summary>Copies the saves into the app's folder. The saves themselves are only read.</summary>
    public void CopySaves(Game g) {
      var from = SaveFolders(g); if (from.Count == 0) throw new Problem("There are no saves for this game on this PC."); string to = Path.Combine(SaveCopies(g), DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture)), t = to + ".new"; if (Directory.Exists(to)) return;
      try { long size = 0; foreach (string d in from) foreach (var f in Disk.Files(d)) size += f.Value.Length; Disk.Room(Data, size); foreach (string d in from) foreach (var f in Disk.Files(d)) { string o = Path.Combine(t, Path.GetFileName(Path.GetDirectoryName(d)), f.Key.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(o)); File.Copy(f.Value.FullName, o); } Directory.Move(t, to); }
      catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Wipe(t); throw new Problem("The saves couldn't be copied. Close the game and try again.", e); } catch { Wipe(t); throw; }
    }

    // ---- what the player has finished or skipped ----
    public bool Done(string id, string step) { return State.done.Contains(id + "/" + step); }
    public void SetDone(string id, string step) { if (Done(id, step)) return; State.done.Add(id + "/" + step); Save(); }
  }

  /// <summary>Which controllers Windows gives to games, and in which order.</summary>
  public static class Pads {
    [StructLayout(LayoutKind.Sequential)] struct Pad { public uint packet; public ushort buttons; public byte l, r; public short lx, ly, rx, ry; }
    [StructLayout(LayoutKind.Sequential)] struct Buzzes { public ushort low, high; } [StructLayout(LayoutKind.Sequential)] struct Device { public IntPtr handle; public uint type; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint i, out Pad p); [DllImport("xinput1_4.dll")] static extern uint XInputSetState(uint i, ref Buzzes b);
    [DllImport("user32.dll")] static extern uint GetRawInputDeviceList([Out] Device[] list, ref uint n, uint size); [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW")] static extern uint GetRawInputDeviceInfo(IntPtr h, uint what, byte[] data, ref uint size);
    static string Test { get { return Environment.GetEnvironmentVariable("MIXUTIN_PADS"); } }
    /// <summary>For places 1 to 4: 0 = nothing there, 1 = a controller, 2 = a controller with a button held down.</summary>
    public static int[] See() { var r = new int[4]; for (uint i = 0; i < 4; i++) if (Test != null) r[i] = Test.Length > i && Test[(int)i] >= '0' && Test[(int)i] <= '2' ? Test[(int)i] - '0' : 0; else try { Pad p; if (XInputGetState(i, out p) == 0) r[i] = p.buttons != 0 || p.l > 60 || p.r > 60 ? 2 : 1; } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } return r; }
    /// <summary>Shakes one controller for a moment.</summary>
    public static async Task Buzz(int i) { if (Test != null) return; try { var b = new Buzzes { low = 40000, high = 40000 }; XInputSetState((uint)i, ref b); await Task.Delay(450); b = new Buzzes(); XInputSetState((uint)i, ref b); } catch (DllNotFoundException) { } }
    /// <summary>True when a PlayStation controller is connected that games can't use as it is.</summary>
    public static bool PlayStation() {
      if (Test != null) return Test.Contains("ps"); if (Process.GetProcessesByName("DS4Windows").Length > 0) return false; uint n = 0, size = (uint)Marshal.SizeOf(typeof(Device)); GetRawInputDeviceList(null, ref n, size); if (n == 0) return false; var l = new Device[n]; uint got = GetRawInputDeviceList(l, ref n, size); if (got == uint.MaxValue) return false;
      foreach (var d in l.Take((int)got).Where(d => d.type == 2)) { var b = new byte[32]; b[0] = 32; uint s = 32; if (GetRawInputDeviceInfo(d.handle, 0x2000000b, b, ref s) == uint.MaxValue) continue; if (BitConverter.ToUInt32(b, 8) == 0x054C && BitConverter.ToUInt16(b, 20) == 1 && (BitConverter.ToUInt16(b, 22) == 4 || BitConverter.ToUInt16(b, 22) == 5)) return true; }
      return false;
    }
  }
}
