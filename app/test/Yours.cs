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

  static void P(string s) { }
  static int IndexIn(byte[] b, string name) { return System.Text.Encoding.GetEncoding(28591).GetString(b).IndexOf(name, StringComparison.Ordinal); }
  static void Taken(Old c) { HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); }
  /// <summary>Cases a reviewer found.</summary>
  static void Again() {
    Test("again: other mod's own progress was there first", () => {
      var c = new Old(); Directory.CreateDirectory(c.P("Extra\\deep")); Directory.CreateDirectory(c.P("data\\x")); File.WriteAllText(c.P("Extra\\one.txt"), "one"); File.WriteAllText(c.P("Extra\\deep\\two.txt"), "two"); File.WriteAllText(c.P("lib.dll"), "lib"); File.WriteAllText(c.P("data\\x\\new1.pac"), "new"); File.WriteAllText(c.P("Extra\\progress.json"), "level 3");
      c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); P(c.m.RemoveQuestion(c.m.Get(c.man.id))); var i = c.m.Get(c.man.id); c.m.Copied = false; c.m.Remove(c.man.id); P("game: " + c.Read("Extra\\progress.json") + " copies: " + Saved(c.m, c.man.id) + c.m.RemoveNote(i)); Ok(Saved(c.m, c.man.id).Contains("progress.json"), "no copy of progress");
    });
    Test("again: progress after a turn-off that failed half-way", () => {
      var c = new Old(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); using (new FileStream(c.P("lib.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) P(Say(() => c.m.TurnOff(c.man.id))); P("still in game: " + c.Has("Extra\\progress.json") + " on=" + c.m.Get(c.man.id).on);
      Directory.CreateDirectory(c.P("Extra")); File.WriteAllText(c.P("Extra\\progress.json"), "level 0"); c.Fresh(); P(string.Join(" ", c.m.Recover())); c.m.Remove(c.man.id); P(Saved(c.m, c.man.id)); Ok(Saved(c.m, c.man.id).Contains("level 9"), "level 9 lost");
    });
    Test("again: mod off, then put in by hand, then on and off", () => {
      var c = new Old(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); File.WriteAllText(c.P("mod.ini"), "[names]\r\np1=Mine\r\n"); c.m.TurnOff(c.man.id); HandMade(c); c.m.TurnOn(c.man.id, true); P(c.Read("mod.ini").Replace("\r\n", "|")); c.m.Remove(c.man.id); P(Saved(c.m, c.man.id)); Ok(Saved(c.m, c.man.id).Contains("level 9"), "level 9 lost"); Ok(Saved(c.m, c.man.id).Contains("Mine"), "settings lost");
    });
    Test("again: the same, settings only", () => { var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Change(c.id, c.F("p1"), "Mine"); c.m.TurnOff(c.id); File.WriteAllText(c.P("hook.dll"), "OURS 1"); File.WriteAllText(c.P("mod.ini"), Ini0); c.m.TurnOn(c.id); P(c.Read("mod.ini").Replace("\r\n", "|")); c.m.Remove(c.id); P(Saved(c.m, c.id)); Ok(Saved(c.m, c.id).Contains("Mine"), "settings lost"); });
    Test("again: a new version renames the settings file", () => {
      var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Change(c.id, c.F("p1"), "Mine"); var m2 = c.Man("1.1.0"); m2.files[1].path = "new.ini"; m2.settings.file = "new.ini"; c.Add(c.Publish(m2, "OURS 2")); P(c.List() + " " + c.m.RemoveQuestion(c.m.Get(c.id))); c.m.Remove(c.id); P(Saved(c.m, c.id)); Ok(Saved(c.m, c.id).Contains("Mine"), "settings lost");
    });
    Test("again: a new version drops a progress file, off, remove", () => {
      var c = new Old(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); c.man.made = new List<string> { "data/x/*.pac" }; c.Install("1.1.0", "OURS 2"); c.m.TurnOff(c.man.id); c.m.Remove(c.man.id); P(Saved(c.m, c.man.id)); Ok(Saved(c.m, c.man.id).Contains("level 9"), "level 9 lost");
    });
    Test("again: older copy deleted, then Remove", () => { var c = new Old(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); Directory.Delete(c.copy, true); c.Fresh(); P("recover: " + string.Join(" ", c.m.Recover())); var i = c.m.Get(c.man.id); string q = c.m.RemoveQuestion(i); P(q); c.m.Copied = false; c.m.Remove(c.man.id); P("copies: " + Saved(c.m, c.man.id) + "|" + c.m.RemoveNote(i)); Ok(!q.Contains("A copy of") || Saved(c.m, c.man.id) != "", "false text"); });
    Test("again: Add it here in an incomplete chosen copy", () => {
      var c = new Old(); string other = Dir(Guid.NewGuid().ToString("N") + "\\mine"); File.Copy(c.P(c.man.game.exe), Path.Combine(other, c.man.game.exe)); File.SetLastWriteTimeUtc(Path.Combine(other, c.man.game.exe), DateTime.UtcNow.AddHours(-1)); c.m.SetGameDir(c.man.game, other); string real = c.copy; c.copy = other; HandMade(c); File.WriteAllText(c.P("mod.ini"), "[names]\r\np1=Mine\r\n"); Ok(c.m.FoundByHand(c.man), "not offered"); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); var i = c.m.Get(c.man.id); P("in Steam's: " + (i.gameDir == real || Rules.Same(i.gameDir, real)) + " taken=" + i.taken + " p1=" + Ini.Load(Path.Combine(i.gameDir, "mod.ini")).Get("names", "p1") + " copies: " + Saved(c.m, c.man.id) + " mine still: " + c.Read("mod.ini").Trim()); Ok(Rules.Same(i.gameDir, other) || Ini.Load(Path.Combine(i.gameDir, "mod.ini")).Get("names", "p1") == "Mine", "their settings not used");
    });
    Test("again: damaged package of a 1.0.1 install that still opens", () => {
      var c = new Case(); var e = c.Publish(c.Man("1.0.0"), "OURS 1 " + Guid.NewGuid() + Guid.NewGuid()); c.Add(e); string good = c.Read("hook.dll"); c.m.TurnOff(c.id); c.m.Get(c.id).sha256 = null; c.m.Catalog = new Catalog { format = 1, mods = new List<ModEntry> { e } }; string zip = Directory.GetFiles(Path.Combine(c.data, "packages"))[0]; byte[] real = File.ReadAllBytes(zip); int hits = 0; string got = null;
      int from = IndexIn(real, "files/hook.dll") + 14; for (int k = from; k < from + 70; k++) { var b = (byte[])real.Clone(); b[k] ^= 1; File.WriteAllBytes(zip, b); c.m.Get(c.id).sha256 = null; try { c.m.TurnOn(c.id); } catch (Problem) { continue; } if (c.Read("hook.dll") != good) { hits++; got = c.Read("hook.dll"); c.m.TurnOff(c.id); c.m.TurnOn(c.id); Ok(c.Read("hook.dll") != good, "repaired later"); } c.m.TurnOff(c.id); } P(hits + " of 70 flips installed a damaged DLL for good: " + got); Ok(hits == 0, "damaged DLL installed");
    });
    Func<bool, Case> old = busy => { var c = new Case(); File.WriteAllText(c.P("hook.dll"), "OURS self-built"); File.WriteAllText(c.P("mod.ini"), "[names]\r\np1=Vy\r\n"); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); Directory.Delete(c.m.Copies(c.id), true); string f = Path.Combine(c.data, "state.json"); var i = c.m.Get(c.id); if (busy) { i.busy = true; File.WriteAllText(c.P("hook.dll"), "OURS self-built"); } c.m.SaveOptions(); var s = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); foreach (Dictionary<string, object> x in (System.Collections.ArrayList)s["installs"]) foreach (string k in new[] { "taken", "sha256", "dirs", "already", "folders", "made", "variant" }) x.Remove(k); s.Remove("done"); File.WriteAllText(f, json.Serialize(s)); c.Fresh(); return c; };
    Test("again: take-over by 1.0.1 cut short, then this app starts", () => { var c = old(true); P(string.Join(" ", c.m.Recover())); P("game: " + c.List() + " / copies: " + Saved(c.m, c.id)); Ok(Saved(c.m, c.id).Contains("self-built"), "self-built lost"); });
    Test("again: taken over by 1.0.1, Remove question", () => { var c = old(false); string q = c.m.RemoveQuestion(c.m.Get(c.id)); P(q); c.m.Remove(c.id); P("game: " + c.List()); Ok(!q.Contains("how it was"), "false text"); });
    Test("again: taken over with a changed file of the other mod", () => { var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); File.WriteAllText(c.P("Extra\\one.txt"), "my texture"); c.m.Add(c.Publish(), true).Wait(); P(c.m.RemoveQuestion(c.m.Get(c.man.id))); var left = c.m.Remove(c.man.id); P("left said: " + string.Join(",", left) + " game: " + c.List()); Ok(c.Has("Extra\\one.txt") && c.Read("Extra\\one.txt") == "my texture", "lost"); });
    Test("again: taken over, leftover .pac", () => { var c = new Old(); HandMade(c); File.WriteAllText(c.P("data\\x\\mine.pac"), "mine"); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); var left = c.m.Remove(c.man.id); P(string.Join(",", left)); Ok(c.Has("data\\x\\mine.pac"), "pac lost"); });
    Test("again: game folder changed after the exe moved: progress", () => { var c = new Old(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); string other = Dir(Guid.NewGuid().ToString("N") + "\\moved"); foreach (string f in new[] { c.man.game.exe, "big.bin", "data\\z.txt" }) { string to = Path.Combine(other, f); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Move(c.P(f), to); } c.m.SetGameDir(c.man.game, other); P("on=" + c.m.Get(c.man.id).on); string q = c.m.RemoveQuestion(c.m.Get(c.man.id)); c.m.Remove(c.man.id); P(q + " // copies: " + Saved(c.m, c.man.id) + " old folder still has it: " + c.Has("Extra\\progress.json")); Ok(Saved(c.m, c.man.id).Contains("level 9"), "progress not copied"); });
    Test("again: self-built file with a take-over then remove, second take-over", () => { var c = new Old(); Taken(c); c.m.Remove(c.man.id); HandMade(c, "OURS second"); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); Ok(Saved(c.m, c.man.id).Contains("self-built") && Saved(c.m, c.man.id).Contains("second"), Saved(c.m, c.man.id)); });
    Test("again: a 1.0.1 state file loads, turns off, on, updates, removes", () => { var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Change(c.id, c.F("p1"), "Vy"); string f = Path.Combine(c.data, "state.json"); var s = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(f)); foreach (Dictionary<string, object> i in (System.Collections.ArrayList)s["installs"]) foreach (string k in new[] { "taken", "sha256", "dirs", "already", "folders", "made", "variant" }) i.Remove(k); s.Remove("done"); File.WriteAllText(f, json.Serialize(s)); c.Fresh(); Ok(c.m.Recover().Count == 0, "said"); c.m.TurnOff(c.id); c.m.TurnOn(c.id); c.Add(c.Publish(c.Man("1.1.0"), "OURS 2")); Ok(c.Read("mod.ini").Contains("Vy"), "lost"); c.m.Remove(c.id); Ok(c.List() == "" && Saved(c.m, c.id).Contains("Vy"), c.List()); });
  }

  /// <summary>Remove never deletes the last copy of a file that isn't ours.</summary>
  static void LastCopy() {
    Test("last copy: a skin that Off put back stays the player's when Off is repeated", () => {
      foreach (string way in new[] { "off", "remove", "restart" }) {
        var c = new Old(); Directory.CreateDirectory(c.P("data\\x")); File.WriteAllText(c.P("data\\x\\new1.pac"), "my skin"); c.Install(force: true); Ok(c.Read("data\\x\\new1.pac") == "new", "not replaced");
        // locked: the last file on the list, so the skin is back already
        var i = c.m.Get(c.man.id); var l = i.files.First(f => f.path == "hook.dll"); i.files.Remove(l); i.files.Add(l); using (new FileStream(c.P("hook.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) Throws<Problem>(() => c.m.TurnOff(c.man.id)); Ok(c.Read("data\\x\\new1.pac") == "my skin", "not back");
        if (way == "restart") { c.Fresh(); c.m.Recover(); } else if (way == "off") c.m.TurnOff(c.man.id); Ok(way == "remove" || c.Has("data\\x\\new1.pac"), way + ": taken out"); c.m.Remove(c.man.id); Ok(c.Has("data\\x\\new1.pac") && c.Read("data\\x\\new1.pac") == "my skin", way + ": gone");
      }
    });
    Test("last copy: a skin added while the mod was on is copied by Remove", () => {
      foreach (bool off in new[] { true, false }) { var c = new Old(); c.Install(); File.WriteAllText(c.P("data\\x\\skin.pac"), "my skin"); if (off) c.m.TurnOff(c.man.id); var i = c.m.Get(c.man.id); string q = c.m.RemoveQuestion(i); c.m.Copied = false; c.m.Remove(c.man.id); Ok(Saved(c.m, c.man.id).Contains("data/x/skin.pac=my skin"), "off " + off + ": " + Saved(c.m, c.man.id)); Ok(q.Contains("other files that were added or changed") && c.m.RemoveNote(i).Contains("other files that were added or changed") && c.m.RemoveNote(i).Contains("copies\\" + c.man.id), q + c.m.RemoveNote(i)); }
    });
    Test("last copy: saved settings that a retry didn't use are copied", () => {
      var c = new Old(); c.Install(); File.WriteAllText(c.P("mod.ini"), Ini0.Replace("p1=P1", "p1=Newer")); c.m.TurnOff(c.man.id); Ok(File.ReadAllText(Path.Combine(c.data, "saved\\old-mod\\mod.ini")).Contains("p1=Newer"), "not saved");
      // as after a turn-on that failed and couldn't be undone: on the list, with an older file in the game
      var i = c.m.Get(c.man.id); i.on = i.busy = true; i.already = new List<string>(); i.files.Add(new Placed { path = "mod.ini", keep = true, sha256 = "x" }); File.WriteAllText(c.P("mod.ini"), Ini0.Replace("p1=P1", "p1=Older")); c.m.SaveOptions(); c.m.TurnOn(c.man.id, true); c.m.Remove(c.man.id); Ok(Saved(c.m, c.man.id).Contains("p1=Newer"), Saved(c.m, c.man.id));
    });
    Test("last copy: a setting changed after a half-finished Off doesn't touch the player's own file", () => {
      var c = new Case(); File.WriteAllText(c.P("mod.ini"), "[names]\r\np1=Mine\r\n"); c.Add(c.Publish(c.Man("1.0.0", "z.bin"), "OURS 1"), true); using (new FileStream(c.P("z.bin"), FileMode.Open, FileAccess.Read, FileShare.Read)) Throws<Problem>(() => c.m.TurnOff(c.id)); Ok(c.Read("mod.ini").Contains("p1=Mine"), "not back");
      c.m.Change(c.id, c.F("p1"), "Vy"); Ok(c.Read("mod.ini") == "[names]\r\np1=Mine\r\n", "changed: " + c.Read("mod.ini")); Ok(c.m.Read(c.id)[c.F("p1")] == "Vy", "not saved"); c.m.TurnOff(c.id); c.m.TurnOn(c.id, true); Ok(c.m.Read(c.id)[c.F("p1")] == "Vy" && c.Read("mod.ini").Contains("p1=Vy"), "not used"); c.m.Remove(c.id); Ok(c.Read("mod.ini") == "[names]\r\np1=Mine\r\n", "removed");
    });
    Test("last copy: originals that couldn't go back are moved to the copies", () => {
      var c = new Old(); File.WriteAllText(c.P("lib.dll"), "my own lib"); c.Install(force: true); File.WriteAllText(c.P("lib.dll"), "another mod's"); c.m.Copied = false; var left = c.m.Remove(c.man.id); Ok(left.Contains("lib.dll") && c.Read("lib.dll") == "another mod's", "changed file"); Ok(Saved(c.m, c.man.id).Contains("lib.dll=my own lib") && c.m.Copied, Saved(c.m, c.man.id)); string o = Path.Combine(c.data, "originals"); Ok(!Directory.Exists(o) || Directory.GetFiles(o, "*", SearchOption.AllDirectories).Length == 0, "still in originals");
    });
    Test("last copy: a file whose saving was cut short is copied too", () => { var c = new Old(); c.Install(); File.WriteAllText(c.P("data\\x\\skin.pac"), "my skin"); c.m.TurnOff(c.man.id); string s = Path.Combine(c.data, "saved\\old-mod\\data\\x\\skin.pac"); File.Move(s, s + ".mixold"); File.WriteAllText(s + ".mixtmp", "half"); c.m.Remove(c.man.id); Ok(Saved(c.m, c.man.id).Contains("skin.pac=my skin") && !Saved(c.m, c.man.id).Contains("half"), Saved(c.m, c.man.id)); });
  }

  static void Yours() {
    Again();
    LastCopy();
    Test("yours: adding a hand-made install copies settings, progress and a self-built file first", () => {
      var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); Ok(c.m.Get(c.man.id).taken == true && c.m.Copied, "not remembered"); Ok(Saved(c.m, c.man.id) == "Extra/progress.json=level 3,hook.dll=OURS self-built,mod.ini=[names]|p1=Vy|", Saved(c.m, c.man.id));
      c.Fresh(); Ok(c.m.Get(c.man.id).taken == true, "forgotten"); c.Install("1.1.0", "OURS 2"); c.m.TurnOff(c.man.id); c.m.TurnOn(c.man.id); Ok(c.m.Get(c.man.id).taken == true, "forgotten by an update"); Ok(!Saved(c.m, c.man.id).Contains("OURS 1") && !Saved(c.m, c.man.id).Contains("OURS 2"), "our own files copied: " + Saved(c.m, c.man.id));
    });
    Test("yours: Remove says what goes, and keeps settings and progress", () => {
      var c = new Old(); HandMade(c); c.m.TakePack(c.man, c.m.PackByHand(c.man)); c.m.Add(c.Publish()).Wait(); File.WriteAllText(c.P("Extra\\progress.json"), "level 9"); var i = c.m.Get(c.man.id); string q = c.m.RemoveQuestion(i); Ok(q.Contains("already in the game") && q.Contains("Other Mod") && q.Contains("A copy of your settings and progress") && !q.Contains("how it was"), q); c.m.Copied = false; c.m.Remove(c.man.id); Ok(!c.Has("hook.dll") && Saved(c.m, c.man.id).Contains("progress.json=level 9") && Saved(c.m, c.man.id).Contains("progress.json=level 3"), Saved(c.m, c.man.id)); Ok(c.m.RemoveNote(i).Contains("copies\\" + c.man.id), c.m.RemoveNote(i));
      c = new Old(); string clean = c.List(); c.Install(); File.WriteAllText(c.P("Extra\\progress.json"), "level 5"); i = c.m.Get(c.man.id); q = c.m.RemoveQuestion(i); Ok(i.taken == false && q.Contains("goes back to how it was"), q); c.m.TurnOff(c.man.id); c.m.Remove(c.man.id); Ok(c.List() == clean && Saved(c.m, c.man.id).Contains("progress.json=level 5") && Saved(c.m, c.man.id).Contains("mod.ini="), Saved(c.m, c.man.id));
      var s = new Case(); s.Add(s.Publish(s.Man("1.0.0"), "OURS 1")); s.m.Change(s.id, s.F("p1"), "Vy"); q = s.m.RemoveQuestion(s.m.Get(s.id)); Ok(q.Contains("A copy of your settings stays") && !q.Contains("progress"), q); s.m.Remove(s.id); Ok(Saved(s.m, s.id).Contains("p1=Vy"), Saved(s.m, s.id));
    });
    Test("yours: a settings file saved as UTF-8 keeps its letters", () => {
      foreach (bool bom in new[] { true, false }) {
        var utf = new System.Text.UTF8Encoding(bom); string cyr = "\u0416\u0435\u043d\u044f", pol = "\u0141uk"; var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); File.WriteAllText(c.P("mod.ini"), "; \u0416\r\n[names]\r\np1=" + cyr + "\r\n", utf); Func<string> now = () => { var b = File.ReadAllBytes(c.P("mod.ini")); Ok((b[0] == 0xEF) == bom, "BOM changed"); return new System.Text.UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); };
        Ok(c.m.Read(c.id)[c.F("p1")] == cyr, "shown wrong: " + c.m.Read(c.id)[c.F("p1")]); c.m.Change(c.id, c.F("p1"), pol); Ok(now().Contains("p1=" + pol) && now().Contains("; \u0416"), "change: " + now());
        c.Add(c.Publish(c.Man("1.1.0"), "OURS 2")); Ok(now().Contains("p1=" + pol), "update: " + now()); c.m.TurnOff(c.id); c.m.TurnOn(c.id); Ok(c.m.Read(c.id)[c.F("p1")] == pol, "off and on"); c.m.Remove(c.id);
      }
      var a = new Case(); a.Add(a.Publish(a.Man("1.0.0"), "OURS 1")); a.m.Change(a.id, a.F("p1"), "V\u00e4in\u00f6"); Ok(File.ReadAllText(a.P("mod.ini"), System.Text.Encoding.Default).Contains("p1=V\u00e4in\u00f6") && a.m.Read(a.id)[a.F("p1")] == "V\u00e4in\u00f6", "Windows' own code page"); a.m.Remove(a.id);
    });
    Test("yours: the same file is copied once", () => { var c = new Case(); for (int k = 0; k < 3; k++) { c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Remove(c.id); } Ok(Directory.GetFiles(c.m.Copies(c.id), "*", SearchOption.AllDirectories).Length == 1 && c.m.Copied, Saved(c.m, c.id)); });
    Test("yours: a newer or self-built file put in later is copied before it goes", () => {
      var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); File.WriteAllText(c.P("hook.dll"), "OURS mine"); c.m.TurnOff(c.id); Ok(!c.Has("hook.dll") && Saved(c.m, c.id) == "hook.dll=OURS mine", "off: " + Saved(c.m, c.id)); c.m.TurnOn(c.id); File.WriteAllText(c.P("hook.dll"), "OURS other"); c.Add(c.Publish(c.Man("1.1.0"), "OURS 2")); Ok(c.Read("hook.dll") == "OURS 2" && Saved(c.m, c.id) == "hook.dll=OURS mine,hook.dll=OURS other", "update: " + Saved(c.m, c.id));
    });
    Test("yours: normal updates make no copies", () => { var c = new Case(); c.Add(c.Publish(c.Man("1.0.0"), "OURS 1")); c.m.Copied = false; c.Add(c.Publish(c.Man("1.1.0"), "OURS 2")); c.m.TurnOff(c.id); c.m.TurnOn(c.id); Ok(!c.m.HasCopies(c.id) && !c.m.Copied, Saved(c.m, c.id)); });
    Test("yours: someone's own script doesn't make the install ours", () => {
      var c = new Old(); Script(c); File.WriteAllText(c.P("play.cmd"), "start old.exe"); string clean = c.List(); Ok(!c.m.FoundByHand(c.man), "found"); c.m.GetPack(c.man.pack).Wait(); Func<ModEntry> pub = () => { byte[] zip = Old.Zip(z => { z("mod.json", json.Serialize(c.man)); z("files/hook.dll", "OURS 1"); z("files/mod.ini", Ini0); z("files/play.cmd", "rem ours 1"); }); web["/download/" + c.man.id + "/1.0.0"] = zip; return new ModEntry { manifest = c.man, version = "1.0.0", size = zip.Length, sha256 = Sha(zip) }; };
      Throws<ForeignFiles>(() => c.m.Add(pub()).Wait()); c.m.Add(pub(), true).Wait(); Ok(c.m.Get(c.man.id).taken == false, "taken"); c.m.Remove(c.man.id); Ok(c.List() == clean, c.List());
      File.WriteAllText(c.P("play.cmd"), "rem ours, changed"); Ok(!c.m.FoundByHand(c.man), "a script alone"); clean = c.List(); c.m.GetPack(c.man.pack).Wait(); c.m.Add(pub()).Wait(); Ok(c.m.Get(c.man.id).taken == false && Saved(c.m, c.man.id).Contains("play.cmd=rem ours, changed"), Saved(c.m, c.man.id));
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
