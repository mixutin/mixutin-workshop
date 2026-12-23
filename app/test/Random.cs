// Random steps in a made-up older copy of a game: install, take-over, settings, off, on, update, move, remove and restart, with power cuts and locked files.
// Every file of the player's has its own word in it. After each step every word must still be somewhere on the disk, and after Remove in the game or in the copies.
// What was in the game before the mod must be back in its own place.
// The seed is fixed, so a run can be repeated. MIXUTIN_SEED starts somewhere else, without the other tests, and MIXUTIN_ROUNDS makes it longer.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MixutinWorkshop;

static partial class Tests {
  class PowerCut : Exception { public PowerCut() : base("power cut") { } }

  class Player {
    readonly Random r; readonly Old c; readonly List<string> log = new List<string>(); readonly HashSet<string> mine = new HashSet<string>(); readonly Dictionary<string, string> first = new Dictionary<string, string>(); bool byHand; int words, version, skins; public int Steps, Cuts, Locks, Removed; static readonly Encoding Latin = Encoding.GetEncoding(28591);
    static readonly string[] places = { "data/x/new1.pac", "data/x/skin.pac", "data/x/skin.pac", "lib.dll", "Extra/one.txt", "Extra/progress.json", "hook.dll", "mod.ini", "mine/notes.txt" };
    public Player(int seed) {
      r = new Random(seed); c = new Old(); c.man.settings = new Settings { file = "mod.ini", groups = new List<Group> { new Group { title = "t", fields = new List<Field> { new Field { type = "text", section = "names", key = "p1", label = "n", @default = "P1", max = 40 } } } } };
    }
    string Id { get { return c.man.id; } } Install Now { get { return c.m.Get(Id); } }
    string Word() { return "word" + ++words + "."; }
    static IEnumerable<string> Words(string text) { for (int i = text.IndexOf("word"); i >= 0; i = text.IndexOf("word", i + 4)) { int e = text.IndexOf('.', i); if (e > 0) yield return text.Substring(i, e - i + 1); } }
    static IEnumerable<string> Files(string dir) { return (!Directory.Exists(dir) ? new string[0] : Directory.GetFiles(dir, "*", SearchOption.AllDirectories)).OrderBy(Path.GetFileName, StringComparer.Ordinal).ThenBy(f => f.Substring(dir.Length), StringComparer.Ordinal); }
    static string Read(string f) { return Latin.GetString(File.ReadAllBytes(f)); }
    HashSet<string> There(params string[] dirs) { return new HashSet<string>(dirs.SelectMany(Files).Where(f => !f.EndsWith(".mixtmp") && !f.EndsWith(".zip")).SelectMany(f => Words(Read(f)))); }
    string D(string sub) { return Path.Combine(c.data, sub); }

    /// <summary>One of the places. A skin is often a new one.</summary>
    string Place() { string p = places[r.Next(places.Length)]; return p != "data/x/skin.pac" ? p : "data/x/skin" + (skins == 0 || r.Next(3) > 0 ? ++skins : 1 + r.Next(skins)) + ".pac"; }
    /// <summary>The player, or the game, writes a file. What was in it before is theirs to lose.</summary>
    void Put(string path, string text) { string f = c.P(path.Replace('/', '\\')); if (File.Exists(f)) mine.ExceptWith(Words(Read(f)).ToList()); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, text); File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddHours(-1)); mine.UnionWith(Words(text)); var i = Now; if (i == null || !i.on && !i.busy) first[path] = text; else first.Remove(path); }
    string Text(string path) { string w = Word(); return path == "mod.ini" ? "[names]\r\np1=" + w + "\r\n" : path == "hook.dll" && r.Next(2) == 0 ? "OURS " + w : w; }
    void Fail(string why) { throw new Exception(why + "\n      " + string.Join("\n      ", log.Skip(Math.Max(0, log.Count - 25)))); }

    /// <summary>Does something in the app. The power may go, or a file may be in use.</summary>
    void Do(string what, Action job, bool calm = false, Action after = null) {
      int luck = calm ? 0 : r.Next(100); FileStream held = null; bool dead = false; string end = "ok"; Steps++;
      if (luck >= 80) { var l = Files(c.copy).Concat(Files(c.data)).ToList(); string f = l[r.Next(l.Count)]; held = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read); what += ", in use: " + Path.GetFileName(f); Locks++; }
      else if (luck >= 50) { int left = 1 + r.Next(r.Next(2) == 0 ? 8 : 60); bool half = r.Next(2) == 0; Disk.Touch = f => {
        if (dead) throw new PowerCut(); if (--left > 0) return; dead = true; Cuts++; end = "power cut at " + Path.GetFileName(f);
        if (half && File.Exists(f) && File.Exists(f + ".mixtmp")) { string to = Path.GetFileName(f) == "state.json" ? f + ".bak" : f + ".mixold"; File.Delete(to); File.Move(f, to); end += ", halfway"; } // between the two moves of a replacement
        throw new PowerCut(); }; }
      try { job(); } catch (Exception e) { while (e is AggregateException) e = e.InnerException; if (!(e is Problem || e is IOException || e is UnauthorizedAccessException || e is PowerCut)) throw; if (!dead) end = e.GetType().Name + ": " + e.Message.Split('\n')[0]; } finally { Disk.Touch = f => { }; if (held != null) held.Dispose(); }
      log.Add(what + " -> " + end); if (after != null) after(); if (dead) { c.Fresh(); Check(); Do("start again", () => c.m.Recover()); }
    }
    void Check() { var have = There(c.copy, c.data); var lost = mine.Where(w => !have.Contains(w)).ToList(); if (lost.Count > 0) Fail("lost: " + string.Join(" ", lost)); }

    void Change() {
      var i = Now; var x = i.manifest.settings.groups[0].fields[0]; var old = Words(c.m.Read(Id)[x]).ToList(); string w = Word(); Do("change to " + w, () => c.m.Change(Id, x, w), false, () => { if (There(c.copy, c.data).Contains(w)) { mine.ExceptWith(old); mine.Add(w); } });
    }
    void Move() { string to = Path.Combine(c.steam, "moved" + Steps); Directory.Move(c.copy, to); c.copy = to; Do("move the game", () => c.m.SetGameDir(c.man.game, to)); if (!Rules.Same(c.m.GameDir(c.man.game) ?? "", to)) Do("choose the folder again", () => c.m.SetGameDir(c.man.game, to), true); }
    void Install(bool newer) { if (newer || version == 0) version++; string v = "1." + version + ".0"; bool force = r.Next(4) > 0; Do((Now == null ? FoundByHand() ? "take over " : "install " : "update to ") + v + (force ? "" : ", keeping foreign files"), () => { if (!c.m.HasPack(c.man.pack)) c.m.GetPack(c.man.pack).Wait(); c.m.Add(c.Publish(v, "OURS SHIPPED " + v), force).Wait(); }); }
    /// <summary>A self-built file of ours in the game means that the mod was put in by hand. Then all of it is taken over.</summary>
    void Look() { byHand |= c.Has("hook.dll") && !(Now != null && (Now.on || Now.busy)) && c.Read("hook.dll").StartsWith("OURS"); }
    bool FoundByHand() { return c.m.FoundByHand(c.man); }
    void Remove(bool calm = false) {
      Do("remove", () => c.m.Remove(Id), calm); if (Now != null) return; Removed++; if (!byHand) foreach (var x in first) if (!c.Has(x.Key.Replace('/', '\\')) || c.Read(x.Key.Replace('/', '\\')) != x.Value) Fail(x.Key + " was there before the mod and isn't back: " + x.Value.Replace("\r\n", "|")); byHand = false; first.Clear(); foreach (string f in Files(c.copy)) { string p = f.Substring(c.copy.Length + 1).Replace('\\', '/'); if (Words(Read(f)).Any()) first[p] = Read(f); } var have = There(c.copy, D("copies")); var lost = mine.Where(w => !have.Contains(w)).ToList(); if (lost.Count > 0) Fail("not in the game or the copies after Remove: " + string.Join(" ", lost)); if (c.Has("hook.dll") && c.Read("hook.dll").Contains("SHIPPED")) Fail("our file is still in the game");
    }
    public void Go(int steps) {
      foreach (string p in places) if (r.Next(3) == 0) Put(p, Text(p)); Check();
      while (Steps < steps) {
        var i = Now; int k = r.Next(100); Look();
        if (k < 25) { string p = Place(); Put(p, Text(p)); log.Add("write " + p + " word" + words); }
        else if (k < 28) { string p = Place(), f = c.P(p.Replace('/', '\\')); if (File.Exists(f)) { first.Remove(p); mine.ExceptWith(Words(Read(f)).ToList()); File.Delete(f); log.Add("delete " + p); } }
        else if (k < 31) Move(); else if (k < 36) { c.Fresh(); Do("restart", () => c.m.Recover()); }
        else if (i == null) { if (r.Next(3) == 0) foreach (string p in places.Take(8)) Put(p, p == "hook.dll" ? "OURS " + Word() : Text(p)); Look(); Install(r.Next(2) == 0); }
        else if (k < 48) Change(); else if (k < 58) Install(true); else if (k < 70) Remove(); else if (i.on) Do("off", () => c.m.TurnOff(Id)); else Do("on", () => c.m.TurnOn(Id, r.Next(4) > 0));
        Check();
      }
      c.Fresh(); Do("last start", () => c.m.Recover(), true); Look(); if (Now == null) Do("last install", () => { if (!c.m.HasPack(c.man.pack)) c.m.GetPack(c.man.pack).Wait(); c.m.Add(c.Publish("1." + ++version + ".0", "OURS SHIPPED"), true).Wait(); }, true); Check(); if (Now == null) Fail("couldn't be installed"); Remove(true); if (Now != null) Fail("couldn't be removed"); Check();
      foreach (string d in new[] { "saved", "originals" }) if (Files(D(d)).Any()) Fail("still in " + d + ": " + string.Join(", ", Files(D(d)).Select(Path.GetFileName))); var half = Files(c.copy).Where(f => f.EndsWith(".mixtmp") || f.EndsWith(".mixold")).ToList(); if (half.Count > 0) Fail("half-written: " + string.Join(", ", half.Select(Path.GetFileName)));
      if (c.Read("big.bin") != "old data" || c.Read("data\\z.txt") != "last") Fail("the game's own files changed");
    }
  }

  static void Chance() {
    string s = Environment.GetEnvironmentVariable("MIXUTIN_SEED"), k = Environment.GetEnvironmentVariable("MIXUTIN_ROUNDS"); int seed = s == null ? 1 : int.Parse(s), rounds = k == null ? 6 : int.Parse(k), steps = 0, cuts = 0, locks = 0, removed = 0; var t = System.Diagnostics.Stopwatch.StartNew();
    for (int j = seed; j < seed + rounds; j++) { int now = j; Test("random steps lose nothing, seed " + now, () => { var p = new Player(now); try { p.Go(50); } finally { steps += p.Steps; cuts += p.Cuts; locks += p.Locks; removed += p.Removed; } }); }
    Console.WriteLine("      " + steps + " steps, " + cuts + " power cuts, " + locks + " files in use, removed " + removed + " times, " + t.Elapsed.TotalSeconds.ToString("0") + " s"); Ok(cuts > 0 && locks > 0 && removed > 0, "nothing happened");
  }
}
