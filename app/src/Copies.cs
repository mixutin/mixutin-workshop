// What belongs to the player is never thrown away: copies of settings, progress and files the app can't get back, and downloading a mod's own files again.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace MixutinWorkshop {
  public partial class Manager {
    /// <summary>Where copies of the player's own files go. Nothing in the app ever deletes them.</summary>
    public string Copies(string id) { return Path.Combine(Data, "copies", id); }
    public bool HasCopies(string id) { return Directory.Exists(Copies(id)); }
    /// <summary>What the last job put there, with sizes, so the window can say so.</summary>
    readonly Dictionary<string, long> copied = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); public bool Copied { get { return copied.Count > 0; } set { if (!value) copied.Clear(); } }
    /// <summary>Copies one file, unless the very same one is there already.</summary>
    void CopyOf(string id, string path, byte[] b) {
      string root = Copies(id), h = Hash(b); long had; copied.TryGetValue(path, out had); if (Directory.Exists(root)) foreach (string d in Directory.GetDirectories(root)) { string f = Rules.Inside(d, path); if (File.Exists(f) && new FileInfo(f).Length == b.Length && Rules.Hash(f) == h) { copied[path] = Math.Max(had, b.Length); return; } }
      string at = Path.Combine(root, DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture)), to = Rules.Inside(at, path); for (int k = 2; File.Exists(to); k++) to = Rules.Inside(at + " " + k, path); Write(to, b); copied[path] = had + b.Length;
    }
    /// <summary>The player's settings and progress in this mod, as paths in the game.</summary>
    static List<string> Personal(Manifest m, List<string> made) { return Both(m.files.Where(f => f.keep).Select(f => f.path), Both(m.made, made).Where(p => p.IndexOf('*') < 0)); }

    /// <summary>True when somebody put the mod in this folder by hand. Its DLLs decide when it has any, because a small script or text file could be anyone's.</summary>
    static bool ByHand(Manifest m, string dir) { var l = m.files.Where(f => !string.IsNullOrEmpty(f.marker)).ToList(); var dll = l.Where(f => f.path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList(); return (dll.Count > 0 ? dll : l).Any(f => { string p = Rules.Inside(dir, f.path); return File.Exists(p) && Marked(p, f.marker); }); }

    // ---- what the window says about removing ----
    /// <summary>What there is to copy when this mod goes: from the game while it's on, and from our folder.</summary>
    string Mine(Install i) {
      string id = i.manifest.id; var l = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); Action<string, string> add = (p, f) => { if (File.Exists(f)) l[p] = new FileInfo(f).Length; }; foreach (string p in Laid(id)) add(p, Kept(id, p));
      if ((i.on || i.busy) && Directory.Exists(i.gameDir)) { var made = i.already == null ? None : Made(i.gameDir, i.made ?? i.manifest.made ?? None, i.files).Except(i.already, StringComparer.OrdinalIgnoreCase).ToList(); foreach (string p in Both(made, Personal(i.manifest, i.made))) add(p, Rules.Inside(i.gameDir, p)); }
      else foreach (var o in Originals(id)) add(o.Value, o.Key); return Called(l, i.manifest, Personal(i.manifest, i.made));
    }
    /// <summary>A few words for these files, with their size when it's large.</summary>
    static string Called(Dictionary<string, long> l, Manifest m, List<string> personal) {
      Func<string, bool> keep = p => m.files.Any(f => f.keep && Rules.Same(f.path, p)), own = p => personal.Contains(p, StringComparer.OrdinalIgnoreCase); bool set = l.Keys.Any(keep), far = l.Keys.Any(p => !keep(p) && own(p)), more = l.Keys.Any(p => !keep(p) && !own(p)); long size = l.Values.Sum();
      string s = set && far ? "your settings and progress" : set ? "your settings" : far ? "your progress" : null; if (more) s = s == null ? "files that were added or changed" : s + (set && far ? ", and of " : " and of ") + "other files that were added or changed"; return s == null ? null : s + (size > 20 << 20 ? " (" + Disk.Size(size) + ")" : "");
    }
    List<string> personal = new List<string>();
    public string RemoveQuestion(Install i) {
      var x = i.manifest; string mine = Mine(i), game = x.game.copy != null ? "the older copy of the game" : "your game"; bool there = i.on || i.busy, shared = (i.already ?? None).Any(p => Personal(x, i.made).Contains(p, StringComparer.OrdinalIgnoreCase)); Func<string, string> big = s => char.ToUpperInvariant(s[0]) + s.Substring(1);
      return "Remove " + x.name + "?\n\n" + (!there ? "It's off, so it's already out of " + game + "." : Deleted(i) ? big(game) + " isn't there any more, so only the app's own files go." : i.taken == true ? "It was already in the game when you added it to the app. This takes out all of it" + (x.pack == null ? "" : ", also the files from " + x.pack.name) + "."
        : i.taken == null ? "This takes it out of " + game + ", also if you had put it there yourself." : shared ? "This takes it out of " + game + ". Settings and progress that were there before the mod stay as they are now." : big(game) + " goes back to how it was.")
        + (mine == null ? "" : " A copy of " + mine + " stays in the app's folder.") + (x.saves ? " Your saves aren't touched." : "");
    }
    /// <summary>What we keep for a mod while it's off.</summary>
    List<string> Laid(string id) { string d = Path.Combine(Data, "saved", id); return !Directory.Exists(d) ? new List<string>() : Disk.Files(d).Select(f => f.Key).Where(f => !f.EndsWith(".mixtmp") && !f.EndsWith(".mixold") && Rules.SafePath(f)).ToList(); }
    /// <summary>The game's own files that we still keep for this mod, because something else had changed them in the game: file and path. A folder that made room for another one has a time after its name.</summary>
    List<KeyValuePair<string, string>> Originals(string id) {
      var l = new List<KeyValuePair<string, string>>(); string root = Path.Combine(Data, "originals"); if (!Directory.Exists(root)) return l;
      foreach (string g in Directory.GetDirectories(root)) foreach (string d in Directory.GetDirectories(g).Where(d => Rules.Same(Path.GetFileName(d), id) || Path.GetFileName(d).StartsWith(id + ".", StringComparison.OrdinalIgnoreCase))) foreach (var f in Disk.Files(d)) l.Add(new KeyValuePair<string, string>(f.Value.FullName, f.Key)); return l;
    }
    /// <summary>Moves everything we still keep for a mod that's going to the copies. Safe to repeat: a file goes only after its copy is on the disk.</summary>
    void Rescue(Install i) {
      string id = i.manifest.id, saved = Path.Combine(Data, "saved", id), here = Path.GetDirectoryName(Backup(i.gameDir, id, "x")); Action<string> mend = f => { if (f.EndsWith(".mixold") || f.EndsWith(".mixtmp")) Mend(f.Substring(0, f.Length - 7)); };
      if (Directory.Exists(saved)) foreach (string f in Directory.GetFiles(saved, "*", SearchOption.AllDirectories)) mend(f); foreach (var o in Originals(id)) mend(o.Key);
      var l = Laid(id); foreach (string p in l) CopyOf(id, p, File.ReadAllBytes(Kept(id, p)));
      foreach (var o in Originals(id)) { byte[] b = File.ReadAllBytes(o.Key); string game = SameDir(Path.GetDirectoryName(Path.Combine(here, "x")), o.Key.Substring(0, o.Key.Length - o.Value.Length)) && Rules.SafePath(o.Value) ? Rules.Inside(i.gameDir, o.Value) : null; if (game == null || !File.Exists(game) || !File.ReadAllBytes(game).SequenceEqual(b)) CopyOf(id, o.Value, b); Gone(o.Key); }
      foreach (string p in l) Gone(Kept(id, p)); Empty(saved); Empty(Path.Combine(Data, "originals"));
    }
    /// <summary>Removes folders with no files in them.</summary>
    static void Empty(string dir) { if (!Directory.Exists(dir)) return; foreach (string d in Directory.GetDirectories(dir)) Empty(d); try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    /// <summary>Keeps a file for while the mod is off. When another one is there already, that one is copied first.</summary>
    void Lay(string id, string path, byte[] b) { string k = Kept(id, path); Mend(k); if (File.Exists(k)) { byte[] was = File.ReadAllBytes(k); if (!was.SequenceEqual(b)) CopyOf(id, path, was); } Write(k, b); }
    /// <summary>Where the copies are, for a message. Empty when the last job made none.</summary>
    public string CopyNote(string id, string what) { return Copied ? " A copy of " + what + " is in the app's folder, under copies\\" + id + "." : ""; }
    public string RemoveNote(Install i) { string s = Called(copied, i.manifest, personal); return s == null ? "" : CopyNote(i.manifest.id, s) + (copied.Values.Sum() > 20 << 20 ? " Delete it there if you don't need it." : ""); }

    // ---- the mod's own package ----
    static bool Opens(string zip) { try { using (var z = ZipFile.OpenRead(zip)) foreach (var e in z.Entries) using (var s = e.Open()) s.CopyTo(Stream.Null); return true; } catch (Exception e) when (e is InvalidDataException || e is IOException || e is UnauthorizedAccessException) { return false; } }
    /// <summary>Makes sure the package of an installed mod is here and undamaged. If not, the same version is downloaded again, so settings and progress stay.</summary>
    void Whole(Install i) {
      string id = i.manifest.id, v = i.manifest.version, zip = Package(i.manifest), sha = i.sha256, path = "/download/" + id + "/" + v; bool there = File.Exists(zip); if (there && sha != null && Rules.Hash(zip) == sha) return;
      var e = Catalog == null ? null : Catalog.mods.FirstOrDefault(x => x.manifest.id == id && x.version == v); Release want = e == null ? null : new Release { version = v, sha256 = e.sha256, size = e.size };
      try {
        if (want == null || sha != null && want.sha256 != sha) want = Task.Run(() => Promised(path)).GetAwaiter().GetResult(); if (sha != null && want.sha256 != sha) throw new Problem("The site has other files for this version.");
        if (!there || want.sha256 == null || Rules.Hash(zip) != want.sha256) Task.Run(() => Download(path, want, zip, null)).GetAwaiter().GetResult(); i.sha256 = want.sha256;
      } catch (Exception x) when (x is Problem || x is HttpRequestException || x is OperationCanceledException) {
        if (sha == null && there && Opens(zip)) return; // an older app kept no hash, and the site can't be asked right now
        throw new Problem("The files of " + i.manifest.name + " " + v + " are missing or damaged on this PC, and they couldn't be downloaded again. Your settings and progress are kept. Check your internet connection and try again, or install a newer version if there is one.", x);
      }
    }
    /// <summary>What the site says about a version that isn't its newest.</summary>
    async Task<Release> Promised(string path) {
      using (var stop = new System.Threading.CancellationTokenSource(10000)) using (var ask = new HttpRequestMessage(HttpMethod.Head, Server + path)) using (var r = await http.SendAsync(ask, stop.Token)) { r.EnsureSuccessStatusCode(); IEnumerable<string> h; return new Release { sha256 = r.Headers.TryGetValues("x-sha256", out h) ? h.First() : null, size = r.Content.Headers.ContentLength ?? 0 }; }
    }
    /// <summary>Goes on with a take-over that was cut short. Taking the half-added mod out would take away what the player had put in.</summary>
    void Finish(Install i) { MustFollow(i); Whole(i); Put(Package(i.manifest), i.gameDir, true, null, i.variant); }
  }
}
