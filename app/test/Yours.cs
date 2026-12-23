// Tests for what belongs to the player: mods put in by hand, own settings and progress, and damaged packages. Everything is a stand-in.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using MixutinWorkshop;

static partial class Tests {
  /// <summary>Everything the app keeps for good, as path=text.</summary>
  static string Saved(Manager m, string id) { return !m.HasCopies(id) ? "" : string.Join(",", Directory.GetDirectories(m.Copies(id)).SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories).Select(f => f.Substring(d.Length + 1).Replace('\\', '/') + "=" + File.ReadAllText(f).Replace("\r\n", "|"))).OrderBy(x => x, StringComparer.Ordinal)); }
  static void HandMade(Old c, string dll = "OURS self-built") { ZipFile.ExtractToDirectory(Tmp(Old.Zip(z => { z("Extra/one.txt", "one"); z("Extra/deep/two.txt", "two"); z("Extra/progress.json", "level 3"); z("lib.dll", "lib"); z("data/x/new1.pac", "new"); z("hook.dll", dll); z("mod.ini", "[names]\r\np1=Vy\r\n"); })), c.copy); }
  static void Script(Old c) { c.man.files.Add(new ModFile { path = "play.cmd", marker = "rem ours" }); }

  static void Yours() {
    Test("yours: adding a hand-made install copies settings, progress and a self-built file first", () => {
      var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); Ok(c.m.Get(c.man.id).taken && c.m.Copied, "not remembered"); Ok(Saved(c.m, c.man.id) == "Extra/progress.json=level 3,hook.dll=OURS self-built,mod.ini=[names]|p1=Vy|", Saved(c.m, c.man.id));
      c.Fresh(); Ok(c.m.Get(c.man.id).taken, "forgotten"); c.Install("1.1.0", "OURS 2"); c.m.TurnOff(c.man.id); c.m.TurnOn(c.man.id); Ok(c.m.Get(c.man.id).taken, "forgotten by an update"); Ok(!Saved(c.m, c.man.id).Contains("OURS 1") && !Saved(c.m, c.man.id).Contains("OURS 2"), "our own files copied: " + Saved(c.m, c.man.id));
    });
    Test("yours: Remove says what goes, and keeps settings and progress", () => {
      var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); var i = c.m.Get(c.man.id); string q = c.m.RemoveQuestion(i); Ok(q.Contains("already in the game") && q.Contains("Other Mod") && q.Contains("A copy of your settings and progress") && !q.Contains("how it was"), q); c.m.Copied = false; c.m.Remove(c.man.id); Ok(!c.Has("hook.dll") && Saved(c.m, c.man.id).Contains("progress.json=level 9") && Saved(c.m, c.man.id).Contains("progress.json=level 3"), Saved(c.m, c.man.id)); Ok(c.m.RemoveNote(i).Contains("copies\\" + c.man.id), c.m.RemoveNote(i));
      c = new Old(); string clean = c.List(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 5"); i = c.m.Get(c.man.id); q = c.m.RemoveQuestion(i); Ok(!i.taken && q.Contains("goes back to how it was"), q); c.m.TurnOff(c.man.id); c.m.Remove(c.man.id); Ok(c.List() == clean && Saved(c.m, c.man.id).Contains("progress.json=level 5") && Saved(c.m, c.man.id).Contains("mod.ini="), Saved(c.m, c.man.id));
      var s = new Case(); s.Add(s.Publish(s.Man("1.0.0"), "OURS 1")); s.m.Change(s.id, s.F("p1"), "Vy"); q = s.m.RemoveQuestion(s.m.Get(s.id)); Ok(q.Contains("A copy of your settings stays") && !q.Contains("progress"), q); s.m.Remove(s.id); Ok(Saved(s.m, s.id).Contains("p1=Vy"), Saved(s.m, s.id));
    });
    Test("yours: the same file is copied once", () => { var c = new Case(); for (int k = 0; k < 3; k++) { c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Remove(c.id); } Ok(Directory.GetFiles(c.m.Copies(c.id), "*", SearchOption.AllDirectories).Length == 1 && c.m.Copied, Saved(c.m, c.id)); });
    Test("yours: a newer or self-built file put in later is copied before it goes", () => {
      var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); File.WriteAllText(c.P("hook.dll"), "OURS mine"); c.m.TurnOff(c.id); Ok(!c.Has("hook.dll") && Saved(c.m, c.id) == "hook.dll=OURS mine", "off: " + Saved(c.m, c.id)); c.m.TurnOn(c.id); File.WriteAllText(c.P("hook.dll"), "OURS other"); c.Add(c.Publish(c.Man("1.1.0"), "OURS 2")); Ok(c.Read("hook.dll") == "OURS 2" && Saved(c.m, c.id) == "hook.dll=OURS mine,hook.dll=OURS other", "update: " + Saved(c.m, c.id));
    });
    Test("yours: normal updates make no copies", () => { var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Copied = false; c.Add(c.Publish(c.Man("1.1.0"), "OURS 2")); c.m.TurnOff(c.id); c.m.TurnOn(c.id); Ok(!c.m.HasCopies(c.id) && !c.m.Copied, Saved(c.m, c.id)); });
    Test("yours: someone's own script doesn't make the install ours", () => {
      var c = new Old(); Script(c); File.WriteAllText(c.P("play.cmd"), "start old.exe"); string clean = c.List(); Ok(!c.m.FoundByHand(c.man), "found"); c.m.GetPack(c.man.pack).Wait(); Func<ModEntry> pub = () => { byte[] zip = Old.Zip(z => { z("mod.json", json.Serialize(c.man)); z("files/hook.dll", "OURS 1"); z("files/mod.ini", Ini0); z("files/play.cmd", "rem ours 1"); }); web["/download/" + c.man.id + "/1.0.0"] = zip; return new ModEntry { manifest = c.man, version = "1.0.0", size = zip.Length, sha256 = Sha(zip) }; };
      Throws<ForeignFiles>(() => c.m.Add(pub()).Wait()); c.m.Add(pub(), true).Wait(); Ok(!c.m.Get(c.man.id).taken, "taken"); c.m.Remove(c.man.id); Ok(c.List() == clean, c.List());
      File.WriteAllText(c.P("play.cmd"), "rem ours, changed"); Ok(!c.m.FoundByHand(c.man), "a script alone"); clean = c.List(); c.m.GetPack(c.man.pack).Wait(); c.m.Add(pub()).Wait(); Ok(!c.m.Get(c.man.id).taken && Saved(c.m, c.man.id).Contains("play.cmd=rem ours, changed"), Saved(c.m, c.man.id));
    });
    Test("yours: a take-over that was cut short is finished, not undone", () => {
      Func<Old> half = () => { var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); File.WriteAllText(c.P("hook.dll"), "OURS self-built"); File.WriteAllText(c.P("hook.dll.mixtmp"), "half"); var i = c.m.Get(c.man.id); i.busy = true; i.files.First(f => f.path == "hook.dll").before = Sha(B("OURS self-built")); c.m.SaveOptions(); c.Fresh(); return c; };
      var a = half(); var said = a.m.Recover(); Ok(said.Count == 1 && said[0].Contains("finished now"), string.Join(" ", said)); Ok(a.m.Get(a.man.id).on && !a.m.Get(a.man.id).busy && a.Read("hook.dll") == "OURS 1" && a.Read("Extra\\progress.json") == "level 3" && a.Read("mod.ini").Contains("p1=Vy") && !a.Has("hook.dll.mixtmp"), a.List());
      a = half(); Directory.Delete(Path.Combine(a.data, "packs"), true); said = a.m.Recover(); Ok(said.Count == 1 && said[0].Contains("nothing was taken out") && !said[0].Contains("as it was"), string.Join(" ", said)); Ok(a.Read("hook.dll") == "OURS self-built" && a.Read("Extra\\progress.json") == "level 3" && a.Has("lib.dll"), a.List()); a.m.GetPack(a.man.pack).Wait(); a.Fresh(); a.m.Recover(); Ok(a.Read("hook.dll") == "OURS 1" && !a.m.Get(a.man.id).busy, "second try");
      a = half(); a.m.TurnOff(a.man.id); Ok(!a.Has("hook.dll") && Saved(a.m, a.man.id).Contains("hook.dll=OURS self-built") && !a.m.Get(a.man.id).busy, "can still be turned off");
    });
    Test("yours: turning off a taken-over mod that was cut short goes on turning off", () => { var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); using (new FileStream(c.P("lib.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) Throws<Problem>(() => c.m.TurnOff(c.man.id)); c.Fresh(); var said = c.m.Recover(); Ok(!c.m.Get(c.man.id).on && !c.Has("hook.dll") && !said[0].Contains("as it was") && said[0].Contains("kept"), string.Join(" ", said)); });
    Test("yours: a missing or damaged package is downloaded again, and settings stay", () => {
      var c = new Case(); var e = c.Publish(c.Man("1.0.0"), "OURS 1"); c.Add(e); c.m.Change(c.id, c.F("p1"), "Vy"); string zip = Directory.GetFiles(Path.Combine(c.data, "packages"))[0], url = "/download/" + c.id + "/1.0.0"; byte[] real = web[url]; c.m.Catalog = new Catalog { format = 1, mods = new List<ModEntry> { e } };
      foreach (Action spoil in new Action[] { () => File.Delete(zip), () => File.WriteAllText(zip, "bad"), () => { var b = File.ReadAllBytes(zip); b[b.Length / 2] ^= 1; File.WriteAllBytes(zip, b); } }) { c.m.TurnOff(c.id); spoil(); c.m.TurnOn(c.id); Ok(c.Read("hook.dll") == "OURS 1" && c.m.Read(c.id)[c.F("p1")] == "Vy" && Rules.Hash(zip) == Sha(real), "not repaired"); }
      c.m.TurnOff(c.id); File.Delete(zip); web.Remove(url); string say = Say(() => c.m.TurnOn(c.id)); Ok(say.Contains("settings and progress are kept") && !say.Contains("Remove"), say); web[url] = real;
      // an install by app 1.0.1, which kept no hash, of a version that isn't the newest any more
      c.m.Get(c.id).sha256 = null; c.m.Catalog = null; special[url] = x => { x.Response.Headers["x-sha256"] = Sha(real); x.Response.ContentLength64 = real.Length; if (x.Request.HttpMethod != "HEAD") x.Response.OutputStream.Write(real, 0, real.Length); x.Response.Close(); return true; }; c.m.TurnOn(c.id); Ok(c.Read("hook.dll") == "OURS 1" && c.m.Read(c.id)[c.F("p1")] == "Vy" && c.m.Get(c.id).sha256 == Sha(real), "old install");
      c.m.TurnOff(c.id); File.Delete(zip); c.m.Get(c.id).sha256 = Sha(B("else")); Throws<Problem>(() => c.m.TurnOn(c.id)); Ok(c.List() == "" && !File.Exists(zip), "other contents taken"); special.Remove(url);
    });
    Test("older copy: a chosen folder that isn't complete doesn't hide Steam's", () => {
      var c = new Old(false); string other = Dir(Guid.NewGuid().ToString("N") + "\\mine"); c.Download(1); File.Copy(c.P(c.man.game.exe), Path.Combine(other, c.man.game.exe)); File.SetLastWriteTimeUtc(Path.Combine(other, c.man.game.exe), DateTime.UtcNow.AddHours(-1)); Directory.Delete(c.copy, true); c.m.SetGameDir(c.man.game, other); Ok(c.Look().at == CopyAt.Broken && c.Look().dir == other, "alone " + c.Look().at);
      c.now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); c.Log("Downloading depot DEPOT (3 files, 0 MB) ..."); Ok(c.Look().at == CopyAt.Loading, "starting " + c.Look().at); c.Download(2); Ok(c.Look().at == CopyAt.Loading && c.Look().dir == c.copy, "loading"); c.Download(3); c.Log("Downloading depot DEPOT (3 files, 0 MB) ...", "Depot download complete : \"C:\\x\\app_1\\depot_DEPOT\" (manifest 77)"); Ok(c.Look().at == CopyAt.Ready && c.Look().dir == c.copy, "ready " + c.Look().say);
      c.Install(); Ok(c.Has("hook.dll") && !File.Exists(Path.Combine(other, "hook.dll")) && string.Equals(c.m.GameDir(c.man.game), c.copy, StringComparison.OrdinalIgnoreCase), "installed elsewhere"); c.m.Remove(c.man.id);
    });
    Test("older copy: only the room that's really needed is asked for", () => {
      var c = new Old(); var none = new CopyLook { at = CopyAt.None }; long game = c.man.game.copy.size, pack = c.man.pack.size, room = c.man.pack.room; Ok(c.m.Needs(c.man, none, c.steam) == game + pack + 2 * room, "same drive"); Ok(c.m.Needs(c.man, none, "Q:\\Steam") == game + room, "another drive"); Ok(c.m.Needs(c.man, new CopyLook { at = CopyAt.Broken, have = 5 }, "Q:\\Steam") == game - 5 + room, "half there"); c.m.GetPack(c.man.pack).Wait(); Ok(c.m.Needs(c.man, none, c.steam) == game + room, "files here"); c.man.pack = null; Ok(c.m.Needs(c.man, none, c.steam) == game, "no other mod");
    });
  }
}
