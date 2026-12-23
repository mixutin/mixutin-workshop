"""Builds the "Easier Barotrauma" mod from strengths.json and the installed game.

  python build.py                 builds every strength into presets/
  python build.py --game "D:/.../Barotrauma"

The game is only read, to look up which items normally spawn where, so the
extra loot fits the installed version. Run it again after a big game update.
"""
import argparse, copy, json, math, re, shutil
import xml.etree.ElementTree as ET
from collections import OrderedDict
from pathlib import Path

HERE = Path(__file__).resolve().parent
NAME = "Easier Barotrauma"
VERSION = "1.0.0"
P = "mixutineasy_"          # prefix on everything we add, so nothing collides

# Containers that get bonus loot. Normal outposts are left out on purpose:
# taking things there is stealing, and bonus items would not be marked as stolen.
LOOT_AREAS = ("wreck", "abandoned", "beacon", "pirate", "ruin")
LOOT_KINDS = ("storagecab", "engcab", "medcab", "armcab", "secarmcab", "crewcab", "toxcab",
              "supplycab", "reactorcab", "divingcab", "storage", "storagesmall", "storagelarge", "treasure")

# Start items where one is enough, so they are not multiplied.
ONE_IS_ENOUGH = {"safeandsoundsecurity101", "wrench", "crowbar", "screwdriver", "stunbaton", "divingknife",
                 "handheldsonar", "underwaterscooter", "flashlight"}
EXTRA_START_ITEMS = {"oxygentank": 4, "revolverround": 12, "coilgunammobox": 1}


def lower(el):
    return {k.lower(): v for k, v in el.attrib.items()}


def kids(el, tag):
    return [c for c in el if isinstance(c.tag, str) and c.tag.lower() == tag]


def find_game():
    roots = [Path("C:/Program Files (x86)/Steam")]
    try:
        import winreg
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Valve\Steam") as k:
            roots.insert(0, Path(winreg.QueryValueEx(k, "SteamPath")[0]))
    except (ImportError, OSError):
        pass
    for root in list(roots):
        vdf = root / "steamapps/libraryfolders.vdf"
        if vdf.exists():
            roots += [Path(p.replace("\\\\", "/")) for p in re.findall(r'"path"\s+"(.+?)"', vdf.read_text("utf-8"))]
    for root in roots:
        game = root / "steamapps/common/Barotrauma"
        if (game / "Content/ContentPackages/Vanilla.xml").exists():
            return game
    raise SystemExit("Barotrauma was not found. Use --game to point to its folder.")


def merge_variant(base, variant):
    """Same rules as the game: attributes replace (or * / +), nth child merges with nth child."""
    out = copy.deepcopy(base)

    def merge(el, new):
        for k, v in new.attrib.items():
            old = next((a for a in el.attrib if a.lower() == k.lower()), None)
            if old is not None and v[:1] in "*+" and v[1:]:
                a, b = float(el.attrib[old] or 0), float(v[1:])
                v = str(a * b if v[0] == "*" else a + b)
            el.attrib[old or k] = v
        names = [c.tag.lower() for c in new if isinstance(c.tag, str)]
        if "clear" in names:
            for c in list(el):
                el.remove(c)
            after = False
            for c in new:
                if after:
                    el.append(copy.deepcopy(c))
                after = after or (isinstance(c.tag, str) and c.tag.lower() == "clear")
            return
        seen, drop = {}, []
        original = {n: kids(el, n) for n in set(names)}
        for c in new:
            if not isinstance(c.tag, str):
                continue
            tag = c.tag.lower()
            if tag == "clearall":
                gone = {g.tag.lower() for g in c}
                drop += [e for e in el if isinstance(e.tag, str) and e.tag.lower() in gone]
                continue
            i = seen.get(tag, 0)
            seen[tag] = i + 1
            if i < len(original[tag]):
                if not c.attrib and not len(c):
                    drop.append(original[tag][i])
                else:
                    merge(original[tag][i], c)
            else:
                el.append(copy.deepcopy(c))
        for e in drop:
            if e in list(el):
                el.remove(e)
    merge(out, variant)
    return out


class Game:
    def __init__(self, path):
        self.path = path
        root = ET.parse(path / "Content/ContentPackages/Vanilla.xml").getroot()
        self.version = root.get("gameversion")
        self.items = self.load(root, "item", "identifier")
        self.creatures = self.load(root, "character", "speciesname")

    def load(self, root, kind, key):
        raw = OrderedDict()
        for f in kids(root, kind):
            top = ET.parse(self.path / f.get("file")).getroot()
            single = key in lower(top)
            for el in ([top] if single else top):
                if isinstance(el.tag, str) and lower(el).get(key):
                    raw[lower(el)[key].lower()] = el
        done = {}

        def resolve(i):
            if i not in done:
                a = lower(raw[i])
                parent = (a.get("variantof") or a.get("inherit") or "").lower()
                done[i] = merge_variant(resolve(parent), raw[i]) if parent in raw else raw[i]
            return done[i]
        return OrderedDict((i, resolve(i)) for i in raw)

    def tags(self, item):
        return {t.strip().lower() for t in lower(self.items[item]).get("tags", "").split(",")}


def num(x):
    return f"{x:.4g}"


def el(parent, tag, /, **attrs):
    return ET.SubElement(parent, tag, {k: str(v) for k, v in attrs.items()})


def write(root, path, note):
    ET.indent(root, "  ")
    path.write_text('<?xml version="1.0" encoding="utf-8"?>\n<!-- ' + note + " -->\n"
                    + ET.tostring(root, encoding="unicode") + "\n", "utf-8", newline="\n")


def bonus_probability(p, bonus, rare):
    """Common things get a normal bonus, rare things a bigger one."""
    return min(1.0, p * bonus * (rare if p < 0.15 else 1))


# ---------------------------------------------------------------- the pieces

def crew_buff(s):
    root = ET.Element("Afflictions")
    a = el(root, "Affliction", identifier=P + "crew", name="Easier Barotrauma",
           description="More health, faster healing, longer breath and better prices.",
           type="mixutineasy", isbuff="true", limbspecific="false", maxstrength="100",
           resetbetweenrounds="true", hideiconafterdelay="true", showbarinhealthmenu="false",
           healableinmedicalclinic="false", treatmentthreshold="1000", affectmachines="false")
    e = el(a, "Effect", minstrength="0", maxstrength="100", strengthchange="0")
    for stat, v in (("MaximumHealthMultiplier", s["health"]),
                    ("MedicalItemEffectivenessMultiplier", s["medicine"]),
                    ("DebuffDurationMultiplier", -s["debuffs_fade"]),
                    ("HoldBreathMultiplier", s["breath"]),
                    ("StoreSellMultiplier", s["sell"]),
                    ("StoreBuyMultiplier", s["shop_discount"]),
                    ("ShipyardBuyMultiplier", s["shipyard_discount"])):
        el(e, "StatValue", stattype=stat, value=num(v))
    fx = el(e, "StatusEffect", target="Character")
    for kind in ("damage", "burn"):
        el(fx, "ReduceAffliction", type=kind, amount=num(s["heal_per_second"]))
    el(a, "Icon", texture="Content/UI/TalentsIcons2.png", sheetindex="2,6", sheetelementsize="128,128",
       color="10,193,114,255", origin="0,0")

    # The game adds this stat up over the whole crew, so the event below splits it
    # evenly: strength 100 / crew size on each member, and the total stays the same.
    a = el(root, "Affliction", identifier=P + "pay", name="Bonus pay", description="", type="mixutineasy_pay",
           isbuff="true", limbspecific="false", maxstrength="100", resetbetweenrounds="true",
           showiconthreshold="1000", showicontoothersthreshold="1000", showinhealthscannerthreshold="1000",
           healableinmedicalclinic="false", treatmentthreshold="1000", affectmachines="false")
    e = el(a, "Effect", minstrength="0", maxstrength="100", strengthchange="0")
    el(e, "StatValue", stattype="MissionMoneyGainMultiplier", minvalue="0", maxvalue=num(s["mission_money"]))

    # Marks a creature that already got its bonus loot roll.
    a = el(root, "Affliction", identifier=P + "looted", name="Looted", description="", type="mixutineasy_looted",
           isbuff="true", limbspecific="false", maxstrength="1", showiconthreshold="1000",
           showicontoothersthreshold="1000", showinhealthscannerthreshold="1000",
           healableinmedicalclinic="false", treatmentthreshold="1000")
    el(a, "Effect", minstrength="0", maxstrength="1", strengthchange="0")
    return root


def creature_drops(game):
    """species -> {item: average amount}, from the creature's own weighted inventories."""
    drops = OrderedDict()
    for species, c in game.creatures.items():
        a = lower(c)
        if species == "human" or a.get("humanoid", "").lower() == "true" and a.get("hasinfo", "").lower() == "true":
            continue
        if any(kids(ai, "petbehavior") for ai in kids(c, "ai")) or kids(c, "petbehavior"):
            continue
        inv = [(float(lower(i).get("commonness", 1)), [lower(x).get("identifier", "").lower() for x in kids(i, "item")])
               for i in kids(c, "inventory")]
        total = sum(w for w, _ in inv)
        got = OrderedDict()
        for w, items in inv:
            for i in items:
                if i in game.items and total > 0:
                    got[i] = got.get(i, 0) + w / total
        if got:
            drops[species] = got
    return drops


def events(game, s):
    root = ET.Element("Randomevents")
    prefabs = el(root, "EventPrefabs")

    ev = el(prefabs, "ScriptedEvent", identifier=P + "crewevent", commonness="100", triggereventcooldown="false")
    el(ev, "Label", name="again")
    el(ev, "TagAction", criteria="crew", tag="crew", ignoreincapacitatedcharacters="false", continueifnotargetsfound="true")
    fx = el(el(ev, "StatusEffectAction", targettag="crew"), "StatusEffect", target="Character", disabledeltatime="true")
    el(fx, "Affliction", identifier=P + "crew", amount="100")
    most = 16
    for n in range(1, most + 1):
        limits = {"minamount": n} if n == most else {"minamount": n, "maxamount": n}
        ok = el(el(ev, "CountTargetsAction", targettag="crew", **limits), "Success")
        act = el(ok, "StatusEffectAction", targettag="crew")
        el(el(act, "StatusEffect", target="Character", disabledeltatime="true"),
           "ReduceAffliction", identifier=P + "pay", amount="1000")
        el(el(act, "StatusEffect", target="Character", disabledeltatime="true",
              multiplyafflictionsbymaxvitality="true"),
           "Affliction", identifier=P + "pay", amount=num(100 / n))
    el(ev, "WaitAction", time="2")
    el(ev, "GoTo", name="again")

    ev = el(prefabs, "ScriptedEvent", identifier=P + "moneyevent", commonness="100", triggereventcooldown="false")
    check = el(ev, "CheckDataAction", identifier=P + "startmoney_given", condition="eq true")
    el(check, "Success")
    fail = el(check, "Failure")
    el(fail, "SetDataAction", identifier=P + "startmoney_given", value="true", operation="Set")
    el(fail, "MoneyAction", amount=int(s["start_money"]))

    ev = el(prefabs, "ScriptedEvent", identifier=P + "creatureevent", commonness="100", triggereventcooldown="false")
    el(ev, "Label", name="again")
    for species, items in creature_drops(game).items():
        el(ev, "TagAction", criteria="speciesname:" + species, tag=species, team="None",
           ignoreincapacitatedcharacters="false", continueifnotargetsfound="true")
        fx = el(el(ev, "StatusEffectAction", targettag=species), "StatusEffect",
                target="Character", disabledeltatime="true", multiplyafflictionsbymaxvitality="true")
        # Without multiplyafflictionsbymaxvitality the game shrinks the mark on creatures with
        # lots of health, and they would get the bonus loot again every round of this loop.
        el(fx, "Conditional", **{P + "looted": "lte 0"})
        el(fx, "Affliction", identifier=P + "looted", amount="1")
        for item, p in items.items():
            whole = max(1, math.floor(p))
            el(fx, "SpawnItem", identifier=item, spawnposition="ThisInventory", count=whole,
               probability=num(bonus_probability(p / whole, s["creature_loot"], s["rare_boost"])))
    el(ev, "WaitAction", time="2")
    el(ev, "GoTo", name="again")

    # Added next to the game's own event sets, never instead of them. The last two are for the
    # tutorial start, where the game only looks at sets forced to the same spot.
    common = dict(selectalways="true", additive="true", commonness="0.0001", chooserandom="false",
                  allowatstart="true", ignorecooldown="true", ignoreintensity="true",
                  triggereventcooldown="false", delaywhencrewaway="false")
    sets = (("mission", dict(leveltype="LocationConnection", campaign="false")),
            ("travel", dict(leveltype="LocationConnection", campaign="true")),
            ("outpost", dict(leveltype="Outpost", campaign="true")),
            ("firsttravel", dict(leveltype="LocationConnection", campaign="true", forceatdiscoverednr="0", campaigntutorialonly="true")),
            ("secondoutpost", dict(leveltype="Outpost", campaign="true", forceatvisitednr="1", campaigntutorialonly="true")))
    for name, extra in sets:
        st = el(root, "EventSet", identifier=P + name, **common, **extra)
        for e in ("crewevent", "creatureevent") + (() if name == "mission" else ("moneyevent",)):
            el(st, "ScriptedEvent", identifier=P + e)
    return root


def loot_table(game):
    """container tag -> [(item, chance, min, max)] exactly as the game spawns them."""
    table = OrderedDict()
    wanted = {a + k for a in LOOT_AREAS for k in LOOT_KINDS}
    for item, it in game.items.items():
        for pc in kids(it, "preferredcontainer"):
            a = lower(pc)
            if a.get("notcampaign", "").lower() == "true" or a.get("campaignonly", "").lower() == "true":
                continue
            if "minleveldifficulty" in a or "maxleveldifficulty" in a:
                continue
            amount = int(a.get("amount", 0))
            lo, hi = amount or int(a.get("minamount", 0)), amount or int(a.get("maxamount", 0))
            hi = max(lo, hi)
            chance = float(a.get("spawnprobability", 1 if hi else 0))
            if not any(k in a for k in ("amount", "minamount", "maxamount")):
                lo = hi = 1
            if chance <= 0 or hi <= 0:
                continue
            for tag in (a.get("primary", "") + "," + a.get("secondary", "")).split(","):
                tag = tag.strip().lower()
                if tag in wanted and not (tag.startswith("wreck") and "explodesinwater" in game.tags(item)):
                    table.setdefault(tag, []).append((item, chance, lo, hi))
    return table


def loot_bags(game, s):
    """One invisible helper item per kind of container. It spawns inside, adds the bonus loot and vanishes."""
    root = ET.Element("Items")
    for tag, entries in sorted(loot_table(game).items()):
        it = el(root, "Item", identifier=P + "loot_" + tag, name="Bonus loot", description="", category="Misc",
                tags="smallitem", hideinmenus="true", scale="0.5", maxstacksize="1")
        el(it, "PreferredContainer", secondary=tag, amount="1", spawnprobability="1")
        el(it, "Sprite", texture="Content/Items/InventoryIconAtlas2.png", sourcerect="576,128,64,64", origin="0.5,0.5")
        el(it, "Body", width="30", height="30", density="15")
        pick = el(it, "Pickable", slots="Any")
        fx = el(pick, "StatusEffect", type="Always", target="This", oneshot="true", disabledeltatime="true")
        for item, chance, lo, hi in entries:
            el(fx, "SpawnItem", identifier=item, spawnposition="SameInventory", mincount=lo, maxcount=hi,
               probability=num(bonus_probability(chance, s["loot"], s["rare_boost"])))
        el(fx, "Remove")
    return root


def start_items(game, s):
    src = ET.parse(game.path / "Content/Items/StartItems.xml").getroot()
    sets = {lower(x)["identifier"]: x for x in kids(src, "itemset")}

    def amounts(x):
        return OrderedDict((lower(i)["identifier"], (int(lower(i).get("amount", 1)), lower(i))) for i in kids(x, "item"))
    normal = amounts(sets["normal"])
    root = ET.Element("Override")
    top = el(root, "StartItems")
    for ident, x in sets.items():
        items = amounts(x)
        for i, (n, a) in normal.items():        # no difficulty starts with less than "normal" had
            items[i] = (max(n, items.get(i, (0, a))[0]), a)
        for i, n in EXTRA_START_ITEMS.items():
            items[i] = (items.get(i, (0, {}))[0] + n, items.get(i, (0, {}))[1])
        out = el(top, "ItemSet", identifier=ident, order=lower(x).get("order", 0))
        for i, (n, a) in items.items():
            n = n if i in ONE_IS_ENOUGH else math.ceil(n * s["supplies"])
            extra = {"MultiPlayerOnly": "true"} if a.get("multiplayeronly", "").lower() == "true" else {}
            el(out, "Item", identifier=i, amount=n, **extra)
    return root


def build(game, key, s):
    out = HERE / "presets" / key / NAME
    if out.exists():
        shutil.rmtree(out)
    out.mkdir(parents=True)
    note = f"Easier Barotrauma {VERSION} by Mixutin, strength: {key}. Made by build.py for game {game.version}."
    write(crew_buff(s), out / "crew.xml", note + " Easy to edit by hand: 0.5 means +50 percent.")
    write(events(game, s), out / "events.xml", note)
    write(loot_bags(game, s), out / "loot.xml", note)
    write(start_items(game, s), out / "startitems.xml", note)
    root = ET.Element("contentpackage", {"name": NAME, "modversion": VERSION, "corepackage": "false",
                                         "gameversion": game.version})
    for tag, f in (("Afflictions", "crew"), ("Item", "loot"), ("RandomEvents", "events"), ("StartItems", "startitems")):
        el(root, tag, file=f"%ModDir%/{f}.xml")
    write(root, out / "filelist.xml", note)
    return out


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game", type=Path)
    args = ap.parse_args()
    game = Game(args.game or find_game())
    for key, s in json.loads((HERE / "strengths.json").read_text("utf-8")).items():
        build(game, key, s)
        print("built", key)
    # The Mixutin Workshop app installs the normal strength, at the path it has in the game folder.
    app = HERE / "build" / "LocalMods" / NAME
    if app.exists():
        shutil.rmtree(app)
    shutil.copytree(HERE / "presets" / "normal" / NAME, app)
    print(f"game {game.version}: {len(creature_drops(game))} creatures, {len(loot_table(game))} container kinds, "
          f"{sum(map(len, loot_table(game).values()))} loot entries")
