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
    /// <summary>Set when the last job put something there, so the window can say so.</summary>
    public bool Copied;
    /// <summary>Copies one file, unless the very same one is there already.</summary>
    void CopyOf(string id, string path, byte[] b) {
      string root = Copies(id), h = Hash(b); if (Directory.Exists(root)) foreach (string d in Directory.GetDirectories(root)) { string f = Rules.Inside(d, path); if (File.Exists(f) && new FileInfo(f).Length == b.Length && Rules.Hash(f) == h) { Copied = true; return; } }
      string at = Path.Combine(root, DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture)), to = Rules.Inside(at, path); for (int k = 2; File.Exists(to); k++) to = Rules.Inside(at + " " + k, path); Write(to, b); Copied = true;
    }
    /// <summary>The player's settings and progress in this mod, as paths in the game.</summary>
    static List<string> Personal(Manifest m, List<string> made) { return Both(m.files.Where(f => f.keep).Select(f => f.path), Both(m.made, made).Where(p => p.IndexOf('*') < 0)); }

    /// <summary>True when somebody put the mod in this folder by hand. Its DLLs decide when it has any, because a small script or text file could be anyone's.</summary>
    static bool ByHand(Manifest m, string dir) { var l = m.files.Where(f => !string.IsNullOrEmpty(f.marker)).ToList(); var dll = l.Where(f => f.path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).ToList(); return (dll.Count > 0 ? dll : l).Any(f => { string p = Rules.Inside(dir, f.path); return File.Exists(p) && Marked(p, f.marker); }); }

    // ---- what the window says about removing ----
    static string Mine(Install i) { bool set = i.manifest.files.Any(f => f.keep), far = Both(i.manifest.made, i.made).Any(p => p.IndexOf('*') < 0); return set && far ? "your settings and progress" : set ? "your settings" : far ? "your progress" : null; }
    public string RemoveQuestion(Install i) {
      var x = i.manifest; string mine = Mine(i);
      return "Remove " + x.name + "?\n\n" + (i.taken ? "It was already in the game when you added it to the app. This takes out all of it" + (x.pack == null ? "" : ", also the files from " + x.pack.name) + "." : (x.game.copy != null ? "The older copy of the game" : "Your game") + " goes back to how it was.")
        + (mine == null ? "" : " A copy of " + mine + " stays in the app's folder.") + (x.saves ? " Your saves aren't touched." : "");
    }
    /// <summary>Where the copies are, for a message. Empty when the last job made none.</summary>
    public string CopyNote(string id, string what) { return Copied ? " A copy of " + what + " is in the app's folder, under copies\\" + id + "." : ""; }
    public string RemoveNote(Install i) { return CopyNote(i.manifest.id, Mine(i) ?? "files that were changed"); }

    // ---- the mod's own package ----
    static bool Opens(string zip) { try { using (var z = ZipFile.OpenRead(zip)) foreach (var e in z.Entries) using (var s = e.Open()) s.CopyTo(Stream.Null); return true; } catch (Exception e) when (e is InvalidDataException || e is IOException || e is UnauthorizedAccessException) { return false; } }
    /// <summary>Makes sure the package of an installed mod is here and undamaged. If not, the same version is downloaded again, so settings and progress stay.</summary>
    void Whole(Install i) {
      string id = i.manifest.id, v = i.manifest.version, zip = Package(i.manifest), sha = i.sha256; if (File.Exists(zip) && (sha != null ? Rules.Hash(zip) == sha : Opens(zip))) return;
      string path = "/download/" + id + "/" + v; var e = Catalog == null ? null : Catalog.mods.FirstOrDefault(x => x.manifest.id == id && x.version == v); Release want = e == null ? null : new Release { version = v, sha256 = e.sha256, size = e.size };
      try { if (want == null || sha != null && want.sha256 != sha) want = Task.Run(() => Promised(path)).GetAwaiter().GetResult(); if (sha != null && want.sha256 != sha) throw new Problem("The site has other files for this version."); Task.Run(() => Download(path, want, zip, null)).GetAwaiter().GetResult(); }
      catch (Exception x) when (x is Problem || x is HttpRequestException || x is OperationCanceledException) { throw new Problem("The files of " + i.manifest.name + " " + v + " are missing or damaged on this PC, and they couldn't be downloaded again. Your settings and progress are kept. Check your internet connection and try again, or install a newer version if there is one.", x); }
    }
    /// <summary>What the site says about a version that isn't its newest.</summary>
    async Task<Release> Promised(string path) {
      using (var ask = new HttpRequestMessage(HttpMethod.Head, Server + path)) using (var r = await http.SendAsync(ask)) { r.EnsureSuccessStatusCode(); IEnumerable<string> h; return new Release { sha256 = r.Headers.TryGetValues("x-sha256", out h) ? h.First() : null, size = r.Content.Headers.ContentLength ?? 0 }; }
    }
    /// <summary>Goes on with a take-over that was cut short. Taking the half-added mod out would take away what the player had put in.</summary>
    void Finish(Install i) { MustFollow(i); Whole(i); Put(Package(i.manifest), i.gameDir, true, null, i.variant); }
  }
}
