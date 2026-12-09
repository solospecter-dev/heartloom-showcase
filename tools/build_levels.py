#!/usr/bin/env python3
"""
PIXEL MYTH - campaign expansion levels (Phase 9).

Single source of truth for the 8 areas added in Phase 9: one new main-path area per region (between area 2 and the
boss) and one optional side area per region (side quest + lore + harder fights). This script VALIDATES every layout
(bounds, nothing inside walls, every entry/exit/NPC/lore/checkpoint/spawn reachable from the start with the player's
radius, unique lore flags, no encounter triggering on arrival) and then GENERATES
Scripts/Levels/LevelCatalog.Expansion.cs. Edit the specs here, re-run, never hand-edit the generated file.

Usage: python3 tools/build_levels.py            (validate + write)
       python3 tools/build_levels.py --check    (validate only)
"""
import math
import os
import sys
from collections import deque

PLAYER_R = 0.45

# ----------------------------------------------------------------------------- helpers to keep specs short
def ex(id, label, to, entry, pos, size, auto=False, requires=None, locked=None, sets=None):
    return dict(id=id, label=label, to=to, entry=entry, pos=pos, size=size, auto=auto, requires=requires, locked=locked, sets=sets)

def enc(id, center, radius, spawns, elites=()):
    return dict(id=id, center=center, radius=radius, spawns=spawns, elites=list(elites))

def main_area(id, method, name, region, ridx, size, floor, wall, rock, prev_level, prev_entry, prev_label,
              boss_level, boss_label, solids, encounters, gates, events, checkpoints, lore, decos=(), pocket_entry=None):
    hw, hh = size[0] / 2, size[1] / 2
    bx = hw - 5
    return dict(
        id=id, method=method, name=name, region=region, ridx=ridx, size=size, floor=floor, wall=wall, rock=rock,
        entries={"start": (-hw + 3, 0), (pocket_entry or "from_" + boss_from(boss_level)): (bx, hh - 2.6)},
        exits=[ex("back", prev_label, prev_level, prev_entry, (-hw + 0.8, 0), (1.6, 5)),
               ex("boss", boss_label, boss_level, "start", (bx, hh - 0.8), (5, 1.5), auto=True)],
        solids=solids, encounters=encounters, gates=gates, events=events, checkpoints=checkpoints, lore=lore,
        npcs=[], decos=list(decos))

def boss_from(boss_level):
    # area 3 now continues to area 4 but keeps its pocket entry name, so the area-4 "back" exit and old saves line up
    return {"stag_hollow": "stag", "marshal_hall": "hall", "sentinel_core": "core", "vaelor_throne": "throne",
            "wilds_4": "stag", "capital_4": "hall", "loom_4": "core", "outside_4": "throne"}[boss_level]

def side_area(id, method, name, region, ridx, size, floor, wall, rock, parent, parent_entry, back_label, npc,
              solids, encounters, gates, events, checkpoints, lore, decos=()):
    hw, hh = size[0] / 2, size[1] / 2
    return dict(
        id=id, method=method, name=name, region=region, ridx=ridx, size=size, floor=floor, wall=wall, rock=rock,
        entries={"start": (0, -hh + 2.6)},
        exits=[ex("back", back_label, parent, parent_entry, (0, -hh + 0.6), (3, 1.2))],
        solids=solids, encounters=encounters, gates=gates, events=events, checkpoints=checkpoints, lore=lore,
        npcs=[npc], decos=list(decos))

# ----------------------------------------------------------------------------- specs
B, BB, T = "Bitling", "Bonebound", "Thornling"
C, BG = "Clockling", "Brassguard"
SP, W = "Spindler", "Weftling"

LEVELS = [
    # ======================= Region I: The Shattered Wilds
    main_area("wilds_3", "Wilds3", "The Fracture Glade", "Shattered Wilds", 0, (50, 26),
              (0.50, 0.74, 0.70), (0.06, 0.12, 0.10), (0.18, 0.30, 0.32),
              "wilds_2", "from_stag", "Return to Thornwood Hollow", "wilds_4", "Onward to the Weeping Copse",
              solids=[(-15, 7, 5, 4), (-15, -7, 4, 4), (-6, 6, 3, 3), (-6, -8, 4, 3), (3, 7.5, 4, 3), (4, -6, 3, 4),
                      (11, 4.5, 3, 3), (13, -7, 5, 3), (-10, 0, 1.5, 1.5), (14.5, 10.6, 1.2, 4.8)],
              encounters=[enc("ga", (-11, 0), 6, [(B, -7, 2), (B, -7, -2), (B, -6, 0), (B, -8, 4.5), (T, -4, -3)]),
                          enc("gb", (6, 0), 6.5, [(T, 9, 3), (T, 9, -3), (T, 11, 0), (B, 8, 1), (B, 8, -1), (BB, 12, -2)],
                              elites=[(T, 10, 1)]),
                          enc("gc", (19.5, 0), 4, [(BB, 20, 3), (BB, 20, -4), (B, 19, 0), (B, 21, -1), (T, 22, 5)],
                              elites=[(BB, 21, 1)])],
              gates=[(-1.5, 0, 1.2, 26, "ga"), (14.5, 0, 1.2, 26, "gb"), (19.75, 8.8, 10.5, 1.2, "gc")],
              events=[("FractureWarning", "ga", 3), ("CrackBloom", "gb", 3), ("HunterMark", "gc", 3), ("TheHunt", "gc", 10)],
              checkpoints=[(0.5, -2), (16, -2)],
              lore=[("lore_14", (-20, -10), "Split Waystone",
                     ["A waystone, cracked clean in two. Cyan light seeps from the break like sap.",
                      "One half reads \"Home, two hours.\" The other half reads \"Home, never.\""])],
              decos=[(0, 0, 40, 3, (0.35, 0.9, 0.95, 0.10), -9), (-10, 0, 3, 3, (0.4, 0.95, 1.0, 0.18), -8)]),

    side_area("wilds_grove", "WildsGrove", "Mossbell Grove", "Shattered Wilds", 0, (36, 22),
              (0.62, 0.86, 0.58), (0.06, 0.14, 0.08), (0.10, 0.24, 0.12),
              "wilds_1", "from_grove", "Back to the Whisper Path",
              dict(id="fennick", name="Fennick", pos=(-3, -6.4), color=(0.65, 0.85, 0.55), hide="quest_warden_bell_done"),
              solids=[(-11, 4, 4, 4), (-12, -4, 3, 3), (-5, 7, 3, 2), (5, 7, 3, 2), (5, -4, 2, 2), (14, -8, 4, 2)],
              encounters=[enc("nest", (0, 2), 7, [(B, -3, 4), (B, 3, 4), (B, 0, 6), (B, -2, 1), (B, 2, 1), (T, -6, 2), (T, 6, 2)],
                              elites=[(B, 0, 3)]),
                          enc("roots", (14.5, -2), 4, [(BB, 15, 1), (B, 13, -3), (B, 16, -3), (T, 16, 3)])],
              gates=[(9.5, 0, 1.2, 22, "nest")],
              events=[("CrackBloom", "nest", 3), ("FractureWarning", "roots", 2)],
              checkpoints=[(6, -7)],
              lore=[("lore_13", (15, 7.5), "The Mossbell",
                     ["A bronze bell, green with moss, humming faintly though nothing strikes it.",
                      "Carved around the lip: \"Ring at dusk. The warden walks the edge, and the edge holds.\""])],
              decos=[(0, 2, 14, 10, (0.3, 0.6, 0.25, 0.18), -9), (14, 6, 6, 5, (0.9, 0.85, 0.5, 0.10), -8)]),

    # ======================= Region II: The Silent Capital
    main_area("capital_3", "Capital3", "Bellwright's Row", "The Silent Capital", 1, (54, 28),
              (0.78, 0.70, 0.58), (0.16, 0.11, 0.07), (0.34, 0.24, 0.12),
              "capital_2", "from_hall", "Return to the Promenade", "capital_4", "Onward to the Gearwright Arcade",
              solids=[(-16, 7, 5, 4), (-16, -7, 5, 4), (-7, 6, 4, 3), (-6, -6, 3, 4), (4, 9, 6, 3), (5, -5, 4, 3),
                      (15, 5, 3, 4), (16, -9, 5, 3), (9, 1, 1.6, 1.6), (13, 11.6, 1.2, 4.8)],
              encounters=[enc("ra", (-12, 0), 6, [(C, -8, 2), (C, -8, -2), (C, -9, 0), (C, -10, 3), (BG, -5, 1)]),
                          enc("rb", (7, 0), 6.5, [(BG, 11, 2), (BG, 11, -2), (C, 9, -2.5), (C, 10, 3), (C, 12, 0), (T, 13, -3)],
                              elites=[(C, 8, 3.5)]),
                          enc("rc", (19.5, 0), 5.5, [(BG, 21, 3), (BG, 21, -3), (C, 20, 0), (C, 22, 1), (T, 24, -4)],
                              elites=[(BG, 23, 2)])],
              gates=[(-0.5, 0, 1.2, 28, "ra"), (13, 0, 1.2, 28, "rb"), (20, 9.8, 14, 1.2, "rc")],
              events=[("BlackBell", "rb", 3), ("HunterMark", "rc", 3), ("BlackBell", "rc", 10)],
              checkpoints=[(1.5, -2), (14.5, -2)],
              lore=[("lore_16", (-22, -11), "Bellwright's Apology",
                     ["A note pinned under a cracked bell-mould.",
                      "\"I cast the Black Bell to mark the hour. I did not know the Marshal meant to stop it there. Forgive the bell. It only did what I made it for.\""])],
              decos=[(0, 0, 48, 2.4, (0.45, 0.38, 0.28, 0.45), -9)]),

    side_area("capital_records", "CapitalRecords", "The Hall of Records", "The Silent Capital", 1, (40, 22),
              (0.82, 0.74, 0.60), (0.16, 0.11, 0.07), (0.38, 0.26, 0.14),
              "capital_1", "from_records", "Back to the Muted Gate",
              dict(id="ansel", name="Brother Ansel", pos=(-3, -6.4), color=(0.95, 0.8, 0.45), hide="quest_unwound_clock_done"),
              solids=[(-14, 4, 6, 1.2), (-14, -1, 6, 1.2), (-14, -6, 6, 1.2), (5, 7, 6, 1.2), (14, 3, 6, 1.2), (14, -6, 6, 1.2)],
              encounters=[enc("patrol", (0, 2), 7, [(BG, -4, 3), (BG, 4, 3), (BG, 0, 6), (C, -2, 0), (C, 2, 0), (C, 0, 4)],
                              elites=[(BG, 1, 2)]),
                          enc("vault", (15.5, -1.5), 4.2, [(C, 13, -2), (C, 17, -2), (C, 15, 0), (C, 15, -3.5), (T, 17, 0)])],
              gates=[(9.5, 0, 1.2, 22, "patrol")],
              events=[("BlackBell", "patrol", 4)],
              checkpoints=[(6, -7)],
              lore=[("lore_15", (16, 8), "The Keeper's Ledger",
                     ["Brother Ansel's ledger: every hour the Capital lost, one line each, in tiny careful script.",
                      "The last line: \"The Bell struck. The hour stopped. I kept counting anyway.\""])],
              decos=[(0, 2, 12, 10, (0.6, 0.45, 0.25, 0.12), -9)]),

    # ======================= Region III: The Deep Loom
    main_area("loom_3", "Loom3", "The Frayed Galleries", "The Deep Loom", 2, (52, 30),
              (0.48, 0.48, 0.92), (0.06, 0.05, 0.18), (0.16, 0.14, 0.38),
              "loom_2", "from_core", "Return to the Weaving Halls", "loom_4", "Down the Knotted Stair",
              solids=[(-15, 8, 4, 5), (-14, -8, 5, 4), (-6, 4, 3, 4), (-5, -6, 4, 3), (3, 9, 5, 3), (5, -6, 3, 5),
                      (13, 6, 3, 4), (14, -9, 4, 3), (8, 1.5, 1.5, 1.5), (15.5, 12.6, 1.2, 4.8)],
              encounters=[enc("fa", (-12, 0), 6, [(W, -8, 1), (W, -8, -1), (W, -9, 3), (W, -9, -3), (SP, -4, 1.5), (SP, -3, -2)]),
                          enc("fb", (7, 0), 7, [(SP, 10, 3), (SP, 10, -3), (SP, 12, 0), (BG, 9, -1), (W, 11, 2), (W, 11, -2)],
                              elites=[(W, 9.5, 1)]),
                          enc("fc", (20.5, 0), 4, [(BG, 21, 3), (BG, 21, -3), (SP, 22, 0), (W, 19, 2), (W, 19, -2)],
                              elites=[(SP, 23, 3)])],
              gates=[(-1, 0, 1.2, 30, "fa"), (15.5, 0, 1.2, 30, "fb"), (20.75, 10.8, 10.5, 1.2, "fc")],
              events=[("RealityCollapse", "fb", 3), ("HunterMark", "fc", 3), ("RealityCollapse", "fc", 10)],
              checkpoints=[(1, -2), (17, -2)],
              lore=[("lore_18", (-21, -12), "Unpicked Seam",
                     ["A seam in the floor, unpicked stitch by stitch from below.",
                      "Something was let out here, slowly. Or something was trying very hard to get in."])],
              decos=[(0, 0, 46, 3, (0.5, 0.6, 1.0, 0.12), -8)]),

    side_area("loom_spools", "LoomSpools", "The Spool Gardens", "The Deep Loom", 2, (40, 24),
              (0.52, 0.56, 0.95), (0.06, 0.06, 0.20), (0.20, 0.16, 0.40),
              "loom_1", "from_spools", "Back to the Threadbare Descent",
              dict(id="ilse", name="Weaver Ilse", pos=(-3, -7.4), color=(0.55, 0.7, 1.0), hide="quest_thread_home_done"),
              solids=[(-13, 5, 3, 3), (-14, -3, 3, 3), (-6, 8, 2, 2), (5, 8, 2, 2), (13, 1, 3, 2), (13, -8, 3, 2)],
              encounters=[enc("brood", (0, 2), 7, [(SP, -4, 4), (SP, 4, 4), (SP, 0, 7), (SP, -5, 0), (W, 3, 0), (W, -1, 3), (W, 2, 6)],
                              elites=[(SP, 0, 2)]),
                          enc("garden", (15.5, -3.5), 4, [(W, 13, -4), (W, 17, -4), (W, 15, -2), (BG, 16, -6)])],
              gates=[(9.5, 0, 1.2, 24, "brood")],
              events=[("RealityCollapse", "brood", 4)],
              checkpoints=[(6, -8)],
              lore=[("lore_17", (16, 8), "Ilse's Pattern",
                     ["A pattern-book bound in blue thread. Every page is a path drawn in stitches.",
                      "On the last page, in a different hand: \"If you are reading this, the Loom has not forgotten you. Follow the blue.\""])],
              decos=[(0, 2, 13, 11, (0.35, 0.45, 1.0, 0.14), -9)]),

    # ======================= Region IV: The Kingdom Outside Time
    main_area("outside_3", "Outside3", "The Hall of Still Mirrors", "The Kingdom Outside Time", 3, (54, 30),
              (0.86, 0.88, 0.92), (0.24, 0.24, 0.30), (0.58, 0.62, 0.72),
              "outside_2", "from_throne", "Return to the Gallery", "outside_4", "Onward to the Avenue of Statues",
              solids=[(-17, 8, 3, 4), (-17, -8, 3, 4), (-8, 7, 3, 3), (-8, -7, 3, 3), (2, 8, 3, 4), (2, -8, 3, 4),
                      (12, 6, 3, 3), (12, -7, 3, 3), (6, 0.5, 1.5, 1.5), (15, 12.6, 1.2, 4.8)],
              encounters=[enc("ma", (-12, 0), 6, [(BG, -7, 2), (BG, -7, -2), (W, -9, 3), (W, -9, -3), (C, -5, 0), (C, -10, 0)]),
                          enc("mb", (7, 0), 7, [(SP, 10, 3), (SP, 10, -3), (BB, 9, 1), (BB, 9, -2), (W, 11, 0), (W, 12, 2)],
                              elites=[(SP, 11, -1)]),
                          enc("mc", (20.5, 0), 4.5, [(BB, 21, 3), (BG, 21, -3), (BG, 23, 0), (SP, 19, 2), (C, 22, -4)],
                              elites=[(W, 20, -1)])],
              gates=[(-1, 0, 1.2, 30, "ma"), (15, 0, 1.2, 30, "mb"), (21, 10.8, 12, 1.2, "mc")],
              events=[("BlackBell", "mb", 3), ("RealityCollapse", "mb", 9), ("HunterMark", "mc", 3), ("TheHunt", "mc", 10)],
              checkpoints=[(1, -2), (16.5, -2)],
              lore=[("lore_20", (-22, -12), "A Mirror That Remembers",
                     ["A mirror of frozen water. Your reflection is a little late.",
                      "Behind your reflection, a crowned man is still mid-word, saying \"Stay.\""])],
              decos=[(0, 0, 48, 4, (0.8, 0.9, 1.0, 0.25), -8)]),

    side_area("outside_watch", "OutsideWatch", "Frostwatch Tower", "The Kingdom Outside Time", 3, (40, 24),
              (0.90, 0.90, 0.86), (0.28, 0.26, 0.24), (0.55, 0.58, 0.66),
              "outside_1", "from_watch", "Back to the Frozen Court",
              dict(id="holt", name="Sergeant Holt", pos=(-3, -7.4), color=(0.8, 0.9, 1.0), hide="quest_last_watch_done"),
              solids=[(-14, 6, 4, 2), (-14, -3, 2, 4), (-6, 8.5, 3, 1.5), (5, 8.5, 3, 1.5), (14, 1, 2, 3), (13, -8, 3, 2)],
              encounters=[enc("siege", (0, 2), 7, [(BB, -4, 4), (BB, 4, 4), (BG, -2, 6), (BG, 2, 6), (W, -5, 0), (W, 5, 0), (C, -1, 1), (C, 1, 1)],
                              elites=[(BB, 0, 3)]),
                          enc("walls", (15.5, -3.5), 4, [(SP, 13, -4), (SP, 17, -4), (W, 15, -2), (W, 16, -6)])],
              gates=[(9.5, 0, 1.2, 24, "siege")],
              events=[("HunterMark", "siege", 4), ("BlackBell", "siege", 10)],
              checkpoints=[(6, -8)],
              lore=[("lore_19", (16, 8), "Holt's Sealed Orders",
                     ["Orders under a royal-blue seal, never opened. The wax is still soft, as if poured a moment ago.",
                      "\"Third Watch: hold until relieved.\" No signature. Below, in frost: \"Relieved.\""])],
              decos=[(0, 2, 13, 11, (0.75, 0.85, 1.0, 0.22), -9)]),
]

EVENTS = {"FractureWarning", "HunterMark", "CrackBloom", "TheHunt", "BlackBell", "RealityCollapse"}
KINDS = {B, BB, T, C, BG, SP, W}

# ----------------------------------------------------------------------------- validation
def rect_contains(r, p, pad=0.0):
    x, y, w, h = r
    return abs(p[0] - x) <= w / 2 + pad and abs(p[1] - y) <= h / 2 + pad

LAST_ERRS = {}

def validate(L, existing_lore):
    errs = []
    hw, hh = L["size"][0] / 2, L["size"][1] / 2

    def inside(p, inset):
        return -hw + inset <= p[0] <= hw - inset and -hh + inset <= p[1] <= hh - inset

    def in_solid(p, pad):
        return any(rect_contains(s, p, pad) for s in L["solids"])

    # grid for reachability (gates ignored: they open)
    step = 0.25
    nx, ny = int(L["size"][0] / step) + 1, int(L["size"][1] / step) + 1
    def cell_xy(i, j): return (-hw + i * step, -hh + j * step)
    free = [[inside(cell_xy(i, j), PLAYER_R) and not in_solid(cell_xy(i, j), PLAYER_R) for j in range(ny)] for i in range(nx)]

    def nearest_cell(p):
        return int(round((p[0] + hw) / step)), int(round((p[1] + hh) / step))

    si, sj = nearest_cell(L["entries"]["start"])
    if not (0 <= si < nx and 0 <= sj < ny and free[si][sj]):
        errs.append("start entry blocked"); return errs
    seen = [[False] * ny for _ in range(nx)]
    q = deque([(si, sj)]); seen[si][sj] = True
    while q:
        i, j = q.popleft()
        for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            a, b = i + di, j + dj
            if 0 <= a < nx and 0 <= b < ny and free[a][b] and not seen[a][b]:
                seen[a][b] = True; q.append((a, b))

    def reachable_near(p, radius):
        ci, cj = nearest_cell(p)
        r = int(math.ceil(radius / step))
        for i in range(ci - r, ci + r + 1):
            for j in range(cj - r, cj + r + 1):
                if 0 <= i < nx and 0 <= j < ny and seen[i][j]:
                    x, y = cell_xy(i, j)
                    if (x - p[0]) ** 2 + (y - p[1]) ** 2 <= radius * radius: return True
        return False

    def reachable_rect(pos, size):
        for i in range(nx):
            for j in range(ny):
                if abs(cell_xy(i, j)[0] - pos[0]) > size[0] / 2 + 0.5 or abs(cell_xy(i, j)[1] - pos[1]) > size[1] / 2 + 0.5: continue
                if seen[i][j] and rect_contains((pos[0], pos[1], size[0], size[1]), cell_xy(i, j), 0.35): return True
        return False

    for name, p in L["entries"].items():
        if not inside(p, 0.5) or in_solid(p, 0.5): errs.append(f"entry {name} in wall/out of bounds")
        elif not reachable_near(p, 0.5): errs.append(f"entry {name} unreachable")
    for e in L["exits"]:
        if not reachable_rect(e["pos"], e["size"]): errs.append(f"exit {e['id']} unreachable")
        for name, p in L["entries"].items():
            if e["auto"] and rect_contains((e["pos"][0], e["pos"][1], e["size"][0], e["size"][1]), p, 1.0):
                errs.append(f"auto exit {e['id']} too close to entry {name} (would re-trigger)")
    for en in L["encounters"]:
        if not reachable_near(en["center"], max(1.0, en["radius"] * 0.5)): errs.append(f"encounter {en['id']} centre unreachable")
        if math.dist(en["center"], L["entries"]["start"]) <= en["radius"] + 0.5: errs.append(f"encounter {en['id']} triggers on arrival")
        for (k, x, y) in en["spawns"] + en["elites"]:
            if k not in KINDS: errs.append(f"bad enemy kind {k}")
            if not inside((x, y), 0.7) or in_solid((x, y), 0.45): errs.append(f"{en['id']} spawn {k}@({x},{y}) in wall/out of bounds")
    # an encounter beyond a full-height gate must not reach back across it (two fights would start at once)
    for g in L["gates"]:
        if g[3] < L["size"][1] - 0.1: continue
        for en in L["encounters"]:
            if en["center"][0] > g[0] and en["center"][0] - en["radius"] < g[0] + g[2] / 2 + 0.3:
                errs.append(f"encounter {en['id']} reaches back across the gate at x={g[0]}")
    def reach(closed):
        """Cells reachable from the start with the given gates closed."""
        fr = [row[:] for row in free]
        for g in closed:
            i0, i1, j0, j1 = window(g[0], g[1], g[2] / 2 + PLAYER_R, g[3] / 2 + PLAYER_R)
            for i in range(i0, i1 + 1):
                for j in range(j0, j1 + 1):
                    if rect_contains(g[:4], cell_xy(i, j), PLAYER_R): fr[i][j] = False
        sn = [[False] * ny for _ in range(nx)]
        dq = deque([(si, sj)]); sn[si][sj] = True
        while dq:
            i, j = dq.popleft()
            for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                a2, b2 = i + di, j + dj
                if 0 <= a2 < nx and 0 <= b2 < ny and fr[a2][b2] and not sn[a2][b2]:
                    sn[a2][b2] = True; dq.append((a2, b2))
        return sn

    def window(cx, cy, rx, ry):
        i0, i1 = max(0, int((cx - rx + hw) / step) - 1), min(nx - 1, int((cx + rx + hw) / step) + 1)
        j0, j1 = max(0, int((cy - ry + hh) / step) - 1), min(ny - 1, int((cy + ry + hh) / step) + 1)
        return i0, i1, j0, j1

    def hits_rect(sn, pos, size):
        i0, i1, j0, j1 = window(pos[0], pos[1], size[0] / 2 + 0.4, size[1] / 2 + 0.4)
        return any(sn[i][j] and rect_contains((pos[0], pos[1], size[0], size[1]), cell_xy(i, j), 0.35) for i in range(i0, i1 + 1) for j in range(j0, j1 + 1))

    def hits_circle(sn, c, r):
        i0, i1, j0, j1 = window(c[0], c[1], r, r)
        return any(sn[i][j] and math.dist(cell_xy(i, j), c) <= r for i in range(i0, i1 + 1) for j in range(j0, j1 + 1))

    targets = [("exit " + e["id"], lambda sn, e=e: hits_rect(sn, e["pos"], e["size"])) for e in L["exits"]]
    targets += [("lore " + lo[0], lambda sn, lo=lo: hits_circle(sn, lo[1], 1.2)) for lo in L["lore"]]
    if L.get("shrine"):
        targets.append(("shrine", lambda sn: hits_circle(sn, L["shrine"][1], 1.5)))
    if L.get("trial"):
        targets.append(("trial altar", lambda sn: hits_circle(sn, L["trial"]["altar"], 1.5)))

    # 1) every gate must matter: with ONLY it closed, something must become unreachable (otherwise it can be walked around)
    for g in L["gates"]:
        sn = reach([g])
        if all(t(sn) for _, t in targets): errs.append(f"gate at ({g[0]},{g[1]}) can be walked around (cuts nothing off)")

    # 2) softlock: start with every gate closed; fight whatever circle is reachable, open its gates, repeat to a fixed point
    opened = set()
    while True:
        sn = reach([g for g in L["gates"] if g[4] not in opened])
        new = [en["id"] for en in L["encounters"] if en["id"] not in opened and hits_circle(sn, en["center"], en["radius"])]
        if not new: break
        opened.update(new)
    for name, t in targets:
        if not t(sn): errs.append(f"SOFTLOCK: {name} unreachable once every reachable fight is won")
    if len(opened) != len(L["encounters"]): errs.append("encounters that can never start: " + str({e['id'] for e in L['encounters']} - opened))
    enc_ids = {e["id"] for e in L["encounters"]}
    for g in L["gates"]:
        if g[4] not in enc_ids: errs.append(f"gate opens on missing encounter {g[4]}")
    for (k, eid, d) in L["events"]:
        if k not in EVENTS: errs.append(f"bad event {k}")
        if eid not in enc_ids: errs.append(f"event on missing encounter {eid}")
    for p in L["checkpoints"]:
        if in_solid(p, 0.5) or not reachable_near(p, 0.6): errs.append(f"checkpoint {p} blocked")
        if any(rect_contains(g[:4], p, 0.6) for g in L["gates"]): errs.append(f"checkpoint {p} on a gate")
    for lo in L["lore"]:
        flag, p, title, lines = lo[:4]
        if flag in existing_lore: errs.append(f"lore flag {flag} duplicated")
        existing_lore.add(flag)
        if in_solid(p, 0.5) or not reachable_near(p, 1.2): errs.append(f"lore {flag} unreachable")
    for n in L["npcs"]:
        if in_solid(n["pos"], 0.6) or not reachable_near(n["pos"], 1.2): errs.append(f"npc {n['id']} unreachable")
        for en in L["encounters"]:
            if math.dist(n["pos"], en["center"]) <= en["radius"] + 0.5: errs.append(f"npc {n['id']} inside encounter {en['id']} (fight would start while talking)")
    return errs

# ----------------------------------------------------------------------------- C# generation
def f(v):
    s = ("%.2f" % v).rstrip("0").rstrip(".")
    if s in ("-0", ""): s = "0"
    return s + "f"

def col(c):
    return "new Color(" + ", ".join(f(x) for x in c) + ")"

def cs_str(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'

def gen_level(L):
    o = []
    hw, hh = L["size"][0] / 2, L["size"][1] / 2
    o.append(f"        private static LevelDef {L['method']}()")
    o.append("        {")
    o.append(f"            Color rock = {col(L['rock'])};")
    o.append(f"            var l = new LevelDef {{ Id = {cs_str(L['id'])}, Name = {cs_str(L['name'])}, Region = {cs_str(L['region'])}, RegionIndex = {L['ridx']}, "
             f"Size = new Vector2({f(L['size'][0])}, {f(L['size'][1])}),")
    o.append(f"                FloorTint = {col(L['floor'])}, WallColor = {col(L['wall'])} }};")
    for name, p in L["entries"].items():
        o.append(f"            l.Entry({cs_str(name)}, {f(p[0])}, {f(p[1])});")
    for (x, y, w, h) in L["solids"]:
        o.append(f"            l.Solid({f(x)}, {f(y)}, {f(w)}, {f(h)}, rock);")
    for (x, y, w, h, c, order) in L["decos"]:
        o.append(f"            l.Deco({f(x)}, {f(y)}, {f(w)}, {f(h)}, {col(c)}, {order});")
    for en in L["encounters"]:
        sp = ", ".join(f"(EnemyKind.{k}, {f(x)}, {f(y)})" for (k, x, y) in en["spawns"])
        o.append(f"            l.AddEncounter({cs_str(en['id'])}, {f(en['center'][0])}, {f(en['center'][1])}, {f(en['radius'])}, {sp});")
        for (k, x, y) in en["elites"]:
            o.append(f"            l.AddEliteSpawn({cs_str(en['id'])}, EnemyKind.{k}, {f(x)}, {f(y)});")
    for (x, y, w, h, e) in L["gates"]:
        o.append(f"            l.AddGate({f(x)}, {f(y)}, {f(w)}, {f(h)}, {cs_str(e)});")
    for en in L["encounters"]:
        if en.get("requires"):
            o.append(f"            l.OnlyAfter({cs_str(en['id'])}, {cs_str(en['requires'])});")
    for (k, e, d) in L["events"]:
        o.append(f"            l.AddEvent(RegionEventKind.{k}, {cs_str(e)}, {f(d)});")
    for (x, y) in L["checkpoints"]:
        o.append(f"            l.AddCheckpoint({f(x)}, {f(y)});")
    for lo in L["lore"]:
        flag, p, title, lines = lo[:4]
        o.append(f"            l.AddLore({cs_str(flag)}, {f(p[0])}, {f(p[1])}, {cs_str(title)},")
        o.append("                " + ",\n                ".join(cs_str(x) for x in lines) + ");")
    for lo in L["lore"]:
        if len(lo) > 4 and lo[4]:
            o.append(f"            l.LoreOnlyAfter({cs_str(lo[0])}, {cs_str(lo[4])});")
    if L.get("shrine"):
        kind, sp = L["shrine"]
        o.append(f"            l.Shrine = ShrineKind.{kind}; l.ShrinePos = new Vector2({f(sp[0])}, {f(sp[1])});")
    if L.get("trial"):
        t = L["trial"]
        waves = []
        for wi, wave in enumerate(t["waves"]):
            groups = ", ".join(f"new SpawnGroup(EnemyKind.{k}, {n}, {f(d)}, {f(iv)}{', true' if el else ''})" for (k, n, d, iv, el) in wave)
            waves.append(f"                    new WaveDef(\"Wave {wi + 1}\", {f(3 if wi == 0 else 4)}, {groups}),")
        evs = ", ".join("RegionEventKind." + e for e in t["events"])
        o.append(f"            l.WithTrial(new TrialDef {{ Id = {cs_str(t['id'])}, Name = {cs_str(t['name'])}, AltarPos = new Vector2({f(t['altar'][0])}, {f(t['altar'][1])}), RewardXp = {t['xp']},")
        o.append(f"                Events = new[] {{ {evs} }},")
        o.append("                Waves = new[]")
        o.append("                {")
        o.extend(waves)
        o.append("                } });")
    for n in L["npcs"]:
        hide = f", HideIfFlag = {cs_str(n['hide'])}" if n.get("hide") else ""
        o.append(f"            l.AddNpc(new NpcDef {{ Id = {cs_str(n['id'])}, Name = {cs_str(n['name'])}, Pos = new Vector2({f(n['pos'][0])}, {f(n['pos'][1])}), "
                 f"Color = {col(n['color'])}{hide} }});")
    for e in L["exits"]:
        extra = ""
        if e.get("sets"): extra += f", SetsFlag = {cs_str(e['sets'])}"
        if e["requires"]: extra += f", RequiresFlag = {cs_str(e['requires'])}"
        if e["locked"]: extra += f", LockedMessage = {cs_str(e['locked'])}"
        o.append(f"            l.AddExit(new ExitDef {{ Id = {cs_str(e['id'])}, Label = {cs_str(e['label'])}, ToLevel = {cs_str(e['to'])}, ToEntry = {cs_str(e['entry'])}, "
                 f"Auto = {'true' if e['auto'] else 'false'}, Pos = new Vector2({f(e['pos'][0])}, {f(e['pos'][1])}), Size = new Vector2({f(e['size'][0])}, {f(e['size'][1])}){extra} }});")
    o.append("            return l;")
    o.append("        }")
    return "\n".join(o)

def generate():
    ids = ", ".join(cs_str(L["id"]) for L in LEVELS)
    cases = "\n".join(f"                case {cs_str(L['id'])}: return {L['method']}();" for L in LEVELS)
    body = "\n\n".join(gen_level(L) for L in LEVELS)
    return f"""// <auto-generated> by tools/build_levels.py (Phase 9 campaign expansion). Do not edit by hand: edit the specs and re-run. </auto-generated>
using System.Collections.Generic;
using PixelMyth.Combat;
using UnityEngine;

namespace PixelMyth.Levels
{{
    public static partial class LevelCatalog
    {{
        private static readonly string[] Expansion = {{ {ids} }};

        /// <summary>Phase 9 areas: a new main-path area per region plus one optional side area (side quest) per region.</summary>
        public static IEnumerable<string> ExpansionIds() => Expansion;

        private static LevelDef GetExpansion(string id)
        {{
            switch (id)
            {{
{cases}
                default: return null;
            }}
        }}

{body}
    }}
}}
"""


# ============================================================================= Phase 10: recipe-built areas
# Authored data (names, rosters, events, lore, quests) + a seeded layout. Each recipe tries seeds until validate()
# passes, so every generated area is reachable, softlock-free, with sealing gates and nothing inside walls.
import random

ROSTER = {   # (kind, cost)
    0: [(B, 1), (B, 1), (T, 2), (BB, 3)],
    1: [(C, 1), (C, 1), (BG, 3), (T, 2), (B, 1)],
    2: [(W, 1), (W, 1), (SP, 2), (BG, 3), (T, 2)],
    3: [(W, 1), (SP, 2), (BB, 3), (BG, 3), (C, 1)],
}
EVENT_POOL = {
    0: ["FractureWarning", "CrackBloom", "HunterMark", "TheHunt"],
    1: ["BlackBell", "HunterMark", "TheHunt", "BlackBell"],
    2: ["RealityCollapse", "HunterMark", "TheHunt", "RealityCollapse"],
    3: ["BlackBell", "RealityCollapse", "HunterMark", "TheHunt", "CrackBloom"],
}
STYLE = {    # floor tint, wall colour, rock colour per region (areas vary slightly around these)
    0: ((0.56, 0.80, 0.60), (0.06, 0.13, 0.09), (0.14, 0.26, 0.16)),
    1: ((0.80, 0.72, 0.60), (0.17, 0.12, 0.08), (0.34, 0.24, 0.12)),
    2: ((0.48, 0.52, 0.92), (0.06, 0.06, 0.19), (0.17, 0.15, 0.40)),
    3: ((0.88, 0.88, 0.88), (0.26, 0.25, 0.28), (0.58, 0.60, 0.68)),
}
ZONE = 13.0
MAX_ATTEMPTS = int(os.environ.get("PM_MAX_ATTEMPTS", "200"))
INVALID = []


def _spawns(rng, ridx, budget, x0, x1, y0, y1, solids, elites=0):
    out, el = [], []
    pool = ROSTER[ridx]
    tries = 0
    while budget > 0 and tries < 400:
        tries += 1
        k, c = rng.choice(pool)
        if c > budget: k, c = pool[0]
        p = (round(rng.uniform(x0, x1), 1), round(rng.uniform(y0, y1), 1))
        if any(rect_contains(sd, p, 0.6) for sd in solids): continue
        if any(math.dist(p, q[1:]) < 1.1 for q in out): continue
        out.append((k, p[0], p[1])); budget -= c
    for _ in range(elites):
        for _t in range(60):
            k, c = rng.choice([x for x in pool if x[1] >= 2])
            p = (round(rng.uniform(x0, x1), 1), round(rng.uniform(y0, y1), 1))
            if not any(rect_contains(sd, p, 0.6) for sd in solids): el.append((k, p[0], p[1])); break
    return out, el


def _zone_solids(rng, template, x0, hh, Z=13.0):
    sol = []
    if template == "switchback":
        # two long walls from opposite sides: the path snakes up over the first and down under the second
        sol.append((round(x0 + 3.0, 1), round(-2.0, 1), 1.2, round(2 * hh - 4, 1)))
        sol.append((round(x0 + Z - 2.5, 1), round(2.0, 1), 1.2, round(2 * hh - 4, 1)))
        return sol
    if template == "arena":
        cx = x0 + Z * 0.6
        for a in range(6):
            ang = a * math.tau / 6 + rng.uniform(-0.2, 0.2)
            sol.append((round(cx + math.cos(ang) * 6.5, 1), round(math.sin(ang) * 6.5, 1), 1.6, 1.6))
        return sol
    if template == "pillars":
        for (dx, dy) in ((3.5, 5), (9, 5), (3.5, -5), (9, -5)):
            sol.append((round(x0 + dx + rng.uniform(-0.5, 0.5), 1), round(dy * rng.choice((1, 0.8)), 1), 1.6, 1.6))
        if rng.random() < 0.6: sol.append((round(x0 + 6.5, 1), round(rng.uniform(-1.5, 1.5), 1), 1.2, 1.2))
    elif template == "lanes":
        sol.append((round(x0 + 6.5, 1), 4.2, 7.0, 1.2)); sol.append((round(x0 + 6.5, 1), -4.2, 7.0, 1.2))
        sol.append((round(x0 + rng.uniform(3, 10), 1), round(rng.choice((1, -1)) * (hh - 3), 1), 2.0, 2.0))
    elif template == "ring":
        sol.append((round(x0 + 6.5, 1), 0.0, 3.6, 3.6))
        for _ in range(2):
            sol.append((round(x0 + rng.uniform(2.5, 10.5), 1), round(rng.choice((1, -1)) * rng.uniform(6, hh - 2.5), 1), round(rng.uniform(1.5, 3), 1), round(rng.uniform(1.5, 3), 1)))
    else:  # scatter
        for _ in range(rng.randint(3, 5)):
            w, h = round(rng.uniform(1.5, 4.0), 1), round(rng.uniform(1.5, 4.0), 1)
            sol.append((round(x0 + rng.uniform(1.5 + w / 2, 11.5 - w / 2), 1), round(rng.uniform(-hh + 2.5, hh - 2.5), 1), w, h))
    return sol


def corridor(id, method, name, region, ridx, n_enc, budget, prev, nxt, lore, templates, seed=1,
             pocket_entry=None, side_door=None, aftermath=None, elites=1, height=26, theme_shift=0.0, sets_flag=None, decos=(),
             zone=None, shrine=None):
    """West -> east area: n_enc fights in zones separated by sealing gates; exit east (or a boss pocket, north-east)."""
    Z = zone or ZONE
    hw, hh = (8 + Z * n_enc + 6) / 2, height / 2
    floor, wall, rock = STYLE[ridx]
    floor = tuple(max(0.0, min(1.0, c + theme_shift)) for c in floor)
    for attempt in range(MAX_ATTEMPTS):
        rng = random.Random(seed * 1000 + attempt)
        solids, encounters, gates, events, cps = [], [], [], [], []
        pool = EVENT_POOL[ridx]
        for i in range(n_enc):
            x0 = -hw + 6 + i * Z
            solids += _zone_solids(rng, templates[i % len(templates)], x0, hh, Z)
        exits = [ex("back", prev[2], prev[0], prev[1], (-hw + 0.8, 0), (1.6, 5))]
        entries = {"start": (-hw + 3, 0)}
        if pocket_entry:
            bx = hw - 5
            entries[pocket_entry] = (bx, hh - 2.6)
            exits.append(ex("onward", nxt[2], nxt[0], nxt[1], (bx, hh - 0.8), (5, 1.5), auto=True))
            solids = [sd for sd in solids if not (sd[0] + sd[2] / 2 > hw - 11.5 and sd[1] + sd[3] / 2 > hh - 5.5)]
            solids.append((round(hw - 10.6, 1), round(hh - 2.4, 1), 1.2, 4.8))
        else:
            entries["from_" + nxt[0]] = (hw - 3, 0)
            exits.append(ex("onward", nxt[2], nxt[0], nxt[1], (hw - 0.8, 0), (1.6, 6), auto=True, sets=sets_flag))
        for i in range(n_enc):
            x0 = -hw + 6 + i * Z
            last = i == n_enc - 1
            cx = (x0 + 8 if Z == ZONE else x0 + Z * 0.6) if not (last and pocket_entry) else hw - 8
            cy = 0 if not (last and pocket_entry) else -2
            r = 5.5 if Z <= 14 else 7.5
            sp, el = _spawns(rng, ridx, budget + i, cx - 2.5, min(cx + 4, hw - 2), -hh + 2, hh - 2 if not (last and pocket_entry) else hh - 6, solids, elites if i >= 1 else 0)
            eid = "e" + str(i + 1)
            encounters.append(enc(eid, (cx, cy), r, sp, el))
            events.append((pool[(i + seed) % len(pool)], eid, 3))
            if last: events.append((pool[(i + seed + 1) % len(pool)], eid, 10))
            if last and pocket_entry:
                gates.append((round(hw - 5, 2), round(hh - 4.2, 2), 10.0, 1.2, eid))
            else:
                gates.append((round(x0 + Z, 2), 0, 1.2, height, eid))
                cps.append((round(x0 + Z + 1.8, 1), round(-(hh - 3), 1)))
        if aftermath:
            for j in range(2):
                x0 = -hw + 6 + j * Z
                c = (x0 + 7 if Z == ZONE else x0 + Z * 0.55, round(rng.choice((-1, 1)) * 4.5, 1))
                sp, el = _spawns(rng, ridx, int(budget * 1.5), c[0] - 3, c[0] + 3, c[1] - 3, c[1] + 3, solids, 1)
                encounters.append(dict(id="after" + str(j + 1), center=c, radius=4.0, spawns=sp, elites=el, requires=aftermath["flag"]))
                events.append((pool[(j + 2) % len(pool)], "after" + str(j + 1), 4))
        lore_out = []
        for (flag, title, lines, req) in lore:
            for _t in range(80):
                zx = -hw + 6 + rng.randrange(n_enc) * Z
                p_ = (round(rng.uniform(zx + 2, zx + Z - 2), 1), round(rng.choice((1, -1)) * (hh - 2.5), 1))
                if not any(rect_contains(sd, p_, 1.0) for sd in solids) and math.dist(p_, entries["start"]) > 4: break
            lore_out.append((flag, p_, title, lines, req))
        if side_door:
            sx = -hw + 8
            solids = [sd for sd in solids if not rect_contains((sx, hh - 2, 5, 4), sd[:2], sd[2] / 2 + 0.3)]
            entries["from_" + side_door[0]] = (sx, hh - 2.6)
            exits.append(ex(side_door[0], side_door[1], side_door[0], "start", (sx, hh - 0.8), (3, 1.5)))
        L = dict(id=id, method=method, name=name, region=region, ridx=ridx, size=(hw * 2, height), floor=floor, wall=wall, rock=rock,
                 entries=entries, exits=exits, solids=solids, encounters=encounters, gates=gates, events=events,
                 checkpoints=cps, lore=lore_out, npcs=[], decos=list(decos))
        if shrine:
            L["shrine"] = (shrine, (round(hw - 4, 1), round(hh - 4, 1)))
        if not validate(L, set()):
            return L
    INVALID.append(id + " (" + "; ".join(validate(L, set())[:3]) + ")")
    return L


def side_recipe(id, method, name, region, ridx, parent, parent_entry, back_label, npc, budget, lore, seed=1, size=(40, 24)):
    hw, hh = size[0] / 2, size[1] / 2
    floor, wall, rock = STYLE[ridx]
    for attempt in range(MAX_ATTEMPTS):
        rng = random.Random(seed * 7919 + attempt)
        solids = []
        for _ in range(rng.randint(4, 6)):
            w, h = round(rng.uniform(1.5, 3.5), 1), round(rng.uniform(1.2, 3.0), 1)
            solids.append((round(rng.choice((rng.uniform(-hw + 2.5, -8), rng.uniform(-7, 7), rng.uniform(11, hw - 2.5))), 1),
                           round(rng.uniform(-hh + 4.5, hh - 2), 1), w, h))
        sp, el = _spawns(rng, ridx, budget, -6, 6, -1, hh - 2, solids, 1)
        sp2, el2 = _spawns(rng, ridx, max(4, budget // 2), 12, hw - 2, -hh + 3, hh - 3, solids, 0)
        encs = [enc("nest", (0, 2), 7, sp, el), enc("deep", (15.5, -2.5), 4, sp2, el2)]
        lore_out = [(lo[0], (16, round(hh - 4, 1)), lo[1], lo[2], lo[3] if len(lo) > 3 else None) for lo in lore]
        pool = EVENT_POOL[ridx]
        L = side_area(id, method, name, region, ridx, size, floor, wall, rock, parent, parent_entry, back_label,
                      npc, solids=solids, encounters=encs, gates=[(9.5, 0, 1.2, size[1], "nest")],
                      events=[(pool[seed % len(pool)], "nest", 4), (pool[(seed + 1) % len(pool)], "deep", 2)],
                      checkpoints=[(6, -hh + 4)], lore=lore_out)
        if not validate(L, set()):
            return L
    INVALID.append(id)
    return L


def trial_recipe(id, method, name, region, ridx, parent, parent_entry, back_label, trial_name, seed=1, size=(38, 26)):
    hw, hh = size[0] / 2, size[1] / 2
    floor, wall, rock = STYLE[ridx]
    rng = random.Random(seed)
    solids = [(-9, 5, 1.6, 1.6), (9, 5, 1.6, 1.6), (-9, -4, 1.6, 1.6), (9, -4, 1.6, 1.6), (0, 8, 3, 1.2)]
    pool = [k for k, c in ROSTER[ridx]]
    heavy = [k for k, c in ROSTER[ridx] if c >= 2]
    waves = []
    for w_ in range(8):
        groups = []
        base = 6 + w_ * 2 + ridx * 2
        light = pool[0]
        groups.append((light, base, 0.0, round(max(0.35, 0.9 - w_ * 0.06), 2), False))
        if w_ >= 1: groups.append((rng.choice(heavy), 1 + w_ // 2, 2.0, 3.0, False))
        if w_ >= 3: groups.append((rng.choice(pool), 2 + w_ // 3, 5.0, 1.2, False))
        if w_ >= 5: groups.append((rng.choice(heavy), 1 + (w_ - 5), 6.0, 4.0, True))
        waves.append(groups)
    trial = dict(id=region_id(ridx), name=trial_name, altar=(0, -hh + 6.5), xp=180 + ridx * 80, waves=waves,
                 events=EVENT_POOL[ridx][:3])
    L = dict(id=id, method=method, name=name, region=region, ridx=ridx, size=size, floor=floor, wall=wall, rock=rock,
             entries={"start": (0, -hh + 2.6)}, exits=[ex("back", back_label, parent, parent_entry, (0, -hh + 0.6), (3, 1.2))],
             solids=solids, encounters=[], gates=[], events=[], checkpoints=[], lore=[], npcs=[], decos=[], trial=trial)
    if validate(L, set()): INVALID.append(id)
    return L


def region_id(ridx):
    return ["wilds", "capital", "loom", "outside"][ridx]


def lore1(flag, title, *lines, req=None):
    return (flag, title, list(lines), req)

# ----------------------------------------------------------------------------- Phase 10 content
P10 = []

# ---- Prologue: one more stretch of road before the Lantern ("escaped" now set here)
P10.append(corridor("escape_2", "Escape2", "The Ashen Bridge", "Prologue", 0, 2, 7, ("escape_pass", "from_escape_2", "Back through the Cinder Pass"),
    ("lantern", "start", "Reach the Last Lantern"), [lore1("lore_21", "Charred Ferry Sign",
        "\"Lantern Hill: follow the light. If the light is gone, follow the people.\"",
        "Someone has scratched underneath: \"There are no people. Follow the light.\"")],
    ["scatter", "lanes"], seed=3, sets_flag="escaped", height=22))

# ---- Region I: the Shattered Wilds
R = "Shattered Wilds"
P10 += [
  corridor("wilds_4", "Wilds4", "The Weeping Copse", R, 0, 3, 9, ("wilds_3", "from_stag", "Back to the Fracture Glade"),
    ("wilds_5", "start", "Onward to the Bitling Warrens"), [
        lore1("lore_22", "Weeping Birch", "Sap runs from the bark in slow cyan threads and pools in the moss.",
              "Even the trees here are trying to stitch something shut."),
        lore1("lore_28", "Trampled Ring", "Hoofprints circle this clearing, deep and fresh. The Stag's warding walk, kept up even now.",
              "Something followed the prints after the Stag fell. Something with too many feet.", req="bloom_fragment")],
    ["scatter", "pillars", "ring"], seed=11, side_door=("wilds_trial", "Trial: The Bramble Ring"), aftermath={"flag": "bloom_fragment"}),
  corridor("wilds_5", "Wilds5", "The Bitling Warrens", R, 0, 4, 9, ("wilds_4", "from_wilds_5", "Back to the Weeping Copse"),
    ("wilds_6", "start", "Onward to the Drowned Orchard"), [
        lore1("lore_23", "Gnawed Stitch-Marker", "A waymarker chewed down to its core. The teeth marks glitch: square, then round, then square.",
              "The Bitlings are not animals. They are what is left when the Loom forgets a shape.")],
    ["lanes", "scatter", "pillars", "scatter"], seed=12, side_door=("wilds_bog", "Side path: Gloamwater Bog")),
  corridor("wilds_6", "Wilds6", "The Drowned Orchard", R, 0, 3, 10, ("wilds_5", "from_wilds_6", "Back to the Bitling Warrens"),
    ("wilds_8", "start", "Onward to the Hollowing Path"), [
        lore1("lore_24", "Orchard Ledger", "\"Apples: 41 baskets. Pears: 12. Thread-blight: spreading west.\"",
              "The last line is only a date. It is the night the sky split."),
        lore1("lore_25", "Ferry Hook", "A brass lantern hook, snapped clean, half-sunk in orchard mud. Orla's mark is on the handle.",
              "Whatever took the lantern dragged it north, toward the Antler Gate.", req="quest_ferry_lantern_started")],
    ["ring", "scatter", "pillars"], seed=13, side_door=("wilds_depths_1", "Side path: down into the Rootdeep")),
  corridor("wilds_7", "Wilds7", "The Antler Gate", R, 0, 3, 11, ("wilds_9", "from_wilds_7", "Back to the Stag's Commons"),
    ("stag_hollow", "start", "Enter the Hollow"), [
        lore1("lore_26", "Antler Arch", "Two great antlers, shed long ago, lashed together into a gate. The bark around them has grown into words.",
              "\"Beyond: the warden. Behind: the warded. Between: you.\"")],
    ["pillars", "scatter", "scatter"], seed=14, pocket_entry="from_stag"),
  side_recipe("wilds_bog", "WildsBog", "Gloamwater Bog", R, 0, "wilds_5", "from_wilds_bog", "Back to the Bitling Warrens",
    dict(id="orla", name="Orla", pos=(-3, -7.4), color=(0.6, 0.8, 0.75), hide="quest_ferry_lantern_done"), 10,
    [lore1("lore_27", "Sunken Ferry", "A flat ferry boat, sunk to its rails. Its prow lantern is gone; the bracket is bent outward.",
           "Ferries here never crossed water. They crossed the seam between the Wilds and the dark under it.")], seed=21),
  trial_recipe("wilds_trial", "WildsTrial", "The Bramble Ring", R, 0, "wilds_4", "from_wilds_trial", "Back to the Weeping Copse",
    "The Bramble Ring", seed=31),
]

# ---- Region II: the Silent Capital
R = "The Silent Capital"
P10 += [
  corridor("capital_4", "Capital4", "The Gearwright Arcade", R, 1, 3, 10, ("capital_3", "from_hall", "Back to Bellwright's Row"),
    ("capital_5", "start", "Onward to the Hanging Market"), [
        lore1("lore_29", "Gearwright's Sign", "\"Clocks mended while you wait.\" The shop's own clock has been prised open and its hands removed.",
              "Someone wanted to be very sure it could never be wound again."),
        lore1("lore_35", "Unstopped Pendulum", "A pendulum swings in a dead clock-case. It started the moment the Echo came home.",
              "Brass feet have gathered around it, as if to stop it with their bodies.", req="echo_fragment")],
    ["lanes", "pillars", "scatter"], seed=41, side_door=("capital_trial", "Trial: The Parade Ground"), aftermath={"flag": "echo_fragment"}),
  corridor("capital_5", "Capital5", "The Hanging Market", R, 1, 4, 10, ("capital_4", "from_capital_5", "Back to the Gearwright Arcade"),
    ("capital_6", "start", "Onward to the Courts of Silence"), [
        lore1("lore_30", "Market Scales", "Brass scales, frozen mid-tip. One pan holds a loaf. The other holds a single minute, pressed flat like a flower.",
              "In the Capital, near the end, time itself was currency.")],
    ["scatter", "pillars", "lanes", "ring"], seed=42, side_door=("capital_belfry", "Side path: the Cracked Belfry")),
  corridor("capital_6", "Capital6", "The Courts of Silence", R, 1, 3, 11, ("capital_5", "from_capital_6", "Back to the Hanging Market"),
    ("capital_8", "start", "Onward to the Stair of Hours"), [
        lore1("lore_31", "Verdict Slate", "\"Charge: lateness. Sentence: to be on time, forever.\"",
              "Every slate in the court carries the same verdict, in the same hand."),
        lore1("lore_32", "Severed Bell-Rope", "A bell-rope cut with a single clean stroke. Tamsin's knot-work is still on the grip.",
              "It was cut from below. Someone wanted the belfry silent before the Marshal's bell.", req="quest_toll_living_started")],
    ["pillars", "ring", "scatter"], seed=43, side_door=("capital_depths_1", "Side path: down into the Undercroft")),
  corridor("capital_7", "Capital7", "The Marshal's Approach", R, 1, 3, 12, ("capital_9", "from_capital_7", "Back to the Grand Concourse"),
    ("marshal_hall", "start", "Enter the Marshal's Hall"), [
        lore1("lore_33", "Parade Order", "\"All citizens will stand still at the Black Bell. Those who move will be helped to stop.\"",
              "Underneath, very small, a child's drawing of a bird in flight.")],
    ["lanes", "scatter", "pillars"], seed=44, pocket_entry="from_hall"),
  side_recipe("capital_belfry", "CapitalBelfry", "The Cracked Belfry", R, 1, "capital_5", "from_capital_belfry", "Back to the Hanging Market",
    dict(id="tamsin", name="Tamsin", pos=(-3, -7.4), color=(0.95, 0.7, 0.5), hide="quest_toll_living_done"), 12,
    [lore1("lore_34", "Cracked Bell", "The belfry's bell, split down one side. It was rung so hard, so often, that it broke.",
           "Someone was trying to wake the city. Nobody woke.")], seed=51),
  trial_recipe("capital_trial", "CapitalTrial", "The Parade Ground", R, 1, "capital_4", "from_capital_trial", "Back to the Gearwright Arcade",
    "The Parade Ground", seed=61),
]

# ---- Region III: the Deep Loom
R = "The Deep Loom"
P10 += [
  corridor("loom_4", "Loom4", "The Knotted Stair", R, 2, 3, 11, ("loom_3", "from_core", "Back up to the Frayed Galleries"),
    ("loom_5", "start", "Down to the Shuttle Run"), [
        lore1("lore_36", "Knot Ledger", "Each stair is a knot, and each knot is labelled with a name. Some names are crossed out. Some are rewritten.",
              "The Loom does not keep the dead. It keeps the pattern they made."),
        lore1("lore_42", "Loose Strand", "With the Thread back in the Lantern, the strands here have gone slack, and something is climbing them.",
              "It has learned to hold still between your steps.", req="thread_fragment")],
    ["scatter", "ring", "pillars"], seed=71, side_door=("loom_trial", "Trial: The Spinning Floor"), aftermath={"flag": "thread_fragment"}),
  corridor("loom_5", "Loom5", "The Shuttle Run", R, 2, 4, 11, ("loom_4", "from_loom_5", "Back up the Knotted Stair"),
    ("loom_6", "start", "Down to the Dyer's Vats"), [
        lore1("lore_37", "Broken Shuttle", "A shuttle the size of a cart, shattered on the floor. It ran back and forth for a thousand years.",
              "It stopped the moment the Heartloom let go. The silence down here is the sound of that.")],
    ["lanes", "scatter", "lanes", "pillars"], seed=72, side_door=("loom_hollow", "Side path: the Moth Hollow")),
  corridor("loom_6", "Loom6", "The Dyer's Vats", R, 2, 3, 12, ("loom_5", "from_loom_6", "Back up the Shuttle Run"),
    ("loom_8", "start", "Down into the Weft Maze"), [
        lore1("lore_38", "Vat Ledger", "\"Blue for remembering. Gold for keeping. Violet for letting go.\"",
              "The violet vat is empty. It has been scraped clean, as if someone needed every last drop."),
        lore1("lore_39", "Silk Husk", "A cocoon of grey silk, split open from within. Pell's tag hangs from it: \"Number 9. Hungry.\"",
              "The trail of eaten thread leads deeper, toward the Heartward Gate.", req="quest_moth_cocoon_started")],
    ["ring", "pillars", "scatter"], seed=73, side_door=("loom_depths_1", "Side path: down into the Unravel")),
  corridor("loom_7", "Loom7", "The Heartward Gate", R, 2, 3, 13, ("loom_9", "from_loom_7", "Back to the Great Bobbin Hall"),
    ("sentinel_core", "start", "Enter the Heartloom Core"), [
        lore1("lore_40", "Gate Weave", "The gate is a single tapestry, woven so tight it is harder than stone.",
              "Its pattern shows four figures carrying four lights away from a great frame, in four directions.")],
    ["pillars", "lanes", "scatter"], seed=74, pocket_entry="from_core"),
  side_recipe("loom_hollow", "LoomHollow", "The Moth Hollow", R, 2, "loom_5", "from_loom_hollow", "Back to the Shuttle Run",
    dict(id="pell", name="Pell", pos=(-3, -7.4), color=(0.8, 0.75, 1.0), hide="quest_moth_cocoon_done"), 13,
    [lore1("lore_41", "Moth Register", "Every moth here has a name and a number. They eat broken thread, Pell says, and keep the Loom tidy.",
           "Number 9 has a note beside it: \"Eats good thread too. Watch.\"")], seed=81),
  trial_recipe("loom_trial", "LoomTrial", "The Spinning Floor", R, 2, "loom_4", "from_loom_trial", "Back to the Knotted Stair",
    "The Spinning Floor", seed=91),
]

# ---- Region IV: the Kingdom Outside Time
R = "The Kingdom Outside Time"
P10 += [
  corridor("outside_4", "Outside4", "The Avenue of Statues", R, 3, 3, 12, ("outside_3", "from_throne", "Back to the Hall of Still Mirrors"),
    ("outside_5", "start", "Onward to the Paused Feast"), [
        lore1("lore_43", "Living Statue", "Not a statue. A courtier, frozen mid-bow, frost thick on his eyelashes. He is still warm.",
              "Everyone in the Kingdom is like this. The King did not kill them. He just never let them finish."),
        lore1("lore_49", "Thawing Footprints", "With the Dawn gone from this place, the frost is melting in one long line of footprints.",
              "They lead away from the throne. Some of the courtiers have started, very slowly, to walk.", req="dawn_fragment")],
    ["pillars", "pillars", "scatter"], seed=101, side_door=("outside_trial", "Trial: The Frozen Joust"), aftermath={"flag": "dawn_fragment"}),
  corridor("outside_5", "Outside5", "The Paused Feast", R, 3, 4, 12, ("outside_4", "from_outside_5", "Back to the Avenue of Statues"),
    ("outside_6", "start", "Onward to the Glass Orchard"), [
        lore1("lore_44", "Untouched Banquet", "A banquet laid for a hundred. The wine is mid-pour, hanging in the air in a red ribbon.",
              "At the head of the table, one empty chair. The Queen's.")],
    ["lanes", "ring", "scatter", "pillars"], seed=102, side_door=("outside_vigil", "Side path: the Queen's Vigil")),
  corridor("outside_6", "Outside6", "The Glass Orchard", R, 3, 3, 13, ("outside_5", "from_outside_6", "Back to the Paused Feast"),
    ("outside_8", "start", "Onward to the Hall of Echoed Steps"), [
        lore1("lore_45", "Glass Pear", "A pear, frozen so long it has turned to glass. Inside it, a seed is still trying to grow.",
              "The Kingdom is not dead. It is waiting, and it is very, very tired of waiting."),
        lore1("lore_46", "Wax-Sealed Letter", "A letter sealed with the Queen's wax, caught on a glass branch. The address reads: \"To my husband, when he lets go.\"",
              "Lady Wren will want to know it was here, under the orchard, all along.", req="quest_unfinished_sentence_started")],
    ["scatter", "pillars", "ring"], seed=103, side_door=("outside_depths_1", "Side path: down into the Crypt of Hours")),
  corridor("outside_7", "Outside7", "The Steps of the Held Hour", R, 3, 3, 14, ("outside_9", "from_outside_7", "Back to the Coronation Square"),
    ("vaelor_throne", "start", "Enter the Throne Room"), [
        lore1("lore_47", "Ninety-Nine Steps", "Each step is carved with the same hour. On the last step, someone has chiselled a single minute later.",
              "It is the only thing in the Kingdom that has dared to move forward.")],
    ["pillars", "lanes", "scatter"], seed=104, pocket_entry="from_throne"),
  side_recipe("outside_vigil", "OutsideVigil", "The Queen's Vigil", R, 3, "outside_5", "from_outside_vigil", "Back to the Paused Feast",
    dict(id="wren", name="Lady Wren", pos=(-3, -7.4), color=(0.9, 0.85, 1.0), hide="quest_unfinished_sentence_done"), 14,
    [lore1("lore_48", "Empty Bier", "A bier of white stone, covered in frost-flowers. No body lies on it.",
           "The Queen died the day before the King held his breath. He held it so she would never be one day further gone.")], seed=111),
  trial_recipe("outside_trial", "OutsideTrial", "The Frozen Joust", R, 3, "outside_4", "from_outside_trial", "Back to the Avenue of Statues",
    "The Frozen Joust", seed=121),
  # ---- Finale approach: between the Throne and the Stillness
  corridor("outside_finale", "OutsideFinale", "The Unravelling Stair", R, 3, 3, 15, ("vaelor_throne", "start", "Climb back to the Throne Room"),
    ("outside_finale_2", "start", "Down into the Hush Below"), [
        lore1("lore_50", "Last Thread", "A single thread runs down the stair, taut as a harp string. It hums one note, over and over.",
              "Follow it down and it goes quiet. At the bottom, something is holding the note's breath.")],
    ["scatter", "ring", "pillars"], seed=131, theme_shift=-0.2),
]
LEVELS += P10


# ============================================================================= Phase 11: switchback + arena areas, Depths, prologue/finale
P11 = []

def depths(region_id, ridx, R, names, lores, parent, parent_label, budget, seed):
    """Three floors off area 6; the last returns to area 6 and holds a one-time Treasure vault (rare upgrade)."""
    ids = [f"{region_id}_depths_{i}" for i in (1, 2, 3)]
    out = []
    out.append(corridor(ids[0], f"{region_id.title()}Depths1", names[0], R, ridx, 3, budget, (parent, "from_" + ids[0], parent_label),
                        (ids[1], "start", "Deeper: " + names[1].split(": ")[-1]), [lores[0]], ["switchback", "scatter", "lanes"],
                        seed=seed, theme_shift=-0.12, elites=2))
    out.append(corridor(ids[1], f"{region_id.title()}Depths2", names[1], R, ridx, 3, budget + 2, (ids[0], "from_" + ids[1], "Back up to " + names[0].split(": ")[-1]),
                        (ids[2], "start", "Deeper: " + names[2].split(": ")[-1]), [lores[1]], ["arena", "pillars", "switchback"],
                        seed=seed + 1, theme_shift=-0.18, elites=2, zone=15))
    out.append(corridor(ids[2], f"{region_id.title()}Depths3", names[2], R, ridx, 2, budget + 4, (ids[1], "from_" + ids[2], "Back up to " + names[1].split(": ")[-1]),
                        (parent, "from_" + ids[0], parent_label), [lores[2]], ["arena", "ring"],
                        seed=seed + 2, theme_shift=-0.24, elites=3, zone=18, height=30, shrine="Treasure"))
    return out

def mains(region_id, ridx, R, n8, n9, l8, l9, prev6, budget, seed):
    a8, a9 = f"{region_id}_8", f"{region_id}_9"
    return [
        corridor(a8, f"{region_id.title()}8", n8, R, ridx, 3, budget, (f"{region_id}_6", "from_" + a8, "Back to " + prev6),
                 (a9, "start", "Onward to " + n9), [l8], ["switchback", "switchback", "scatter"], seed=seed, height=24),
        corridor(a9, f"{region_id.title()}9", n9, R, ridx, 2, budget + 4, (a8, "from_" + a9, "Back to " + n8),
                 (f"{region_id}_7", "start", "Onward"), [l9], ["arena", "arena"], seed=seed + 1, zone=20, height=30, elites=2),
    ]

# ---- Prologue: the Cinder Pass (between the Burning Road and the Ashen Bridge)
P11.append(corridor("escape_pass", "EscapePass", "The Cinder Pass", "Prologue", 0, 2, 6, ("escape", "from_bridge", "Back along the Burning Road"),
    ("escape_2", "start", "Onward to the Ashen Bridge"), [lore1("lore_51", "Cart of Bells",
        "A cart of small brass bells, every one of them melted shut.",
        "Your village sold bells to the Capital. Someone made very sure none of these would ever ring.")],
    ["switchback", "scatter"], seed=201, height=22))

R = "Shattered Wilds"
P11 += mains("wilds", 0, R, "The Hollowing Path", "The Stag's Commons",
    lore1("lore_52", "Hollow Trunk", "A tree hollowed out from the inside, its heartwood replaced by a single humming thread.",
          "Some things in the Wilds were not grown. They were stitched, to hold the forest's shape."),
    lore1("lore_53", "Commons Cairn", "A cairn of antlers, shed over centuries, stacked into a careful spiral.",
          "Each one is notched once. The warden counts the years it has kept the edge."),
    "the Drowned Orchard", 11, 301)
P11 += depths("wilds", 0, R, ["Rootdeep: The Tangle", "Rootdeep: Lantern-Worm Galleries", "Rootdeep: The Seed Vault"], [
    lore1("lore_54", "Root-Script", "The roots down here grow in letters. Most of the words are names of trees that no longer exist.",
          "The Wilds remember what they lost, even if no one else does."),
    lore1("lore_55", "Lantern-Worm Nest", "Glow-worms that eat the light of fractured thread. Their bellies shine cyan.",
          "They have been feeding very well since the sky split."),
    lore1("lore_56", "The Seed Vault", "A vault of seeds, each in a stoppered glass vial, each labelled in a careful, ancient hand.",
          "The last shelf is empty but for a card: \"For after. Plant gently.\"")],
    "wilds_6", "Climb back to the Drowned Orchard", 12, 311)

R = "The Silent Capital"
P11 += mains("capital", 1, R, "The Stair of Hours", "The Grand Concourse",
    lore1("lore_57", "Hour Steps", "Every step is stamped with an hour. You climb from one to twelve, and then the steps begin again at one.",
          "The Capital built its stairs so that nobody could ever reach a thirteenth hour."),
    lore1("lore_58", "Concourse Fountain", "A fountain of brass gears where water used to run. The gears still turn, very slowly, against the frost.",
          "Somebody oils them every night. The footprints are small, and they always come back alone."),
    "the Courts of Silence", 12, 401)
P11 += depths("capital", 1, R, ["Undercroft: Gear Sumps", "Undercroft: The Drowned Mint", "Undercroft: The Marshal's Strongroom"], [
    lore1("lore_59", "Sump Log", "\"Drained the gear sumps. Found more brass guards, half-built, waiting to be wound.\"",
          "\"The Marshal says they are for keeping time. I have stopped asking whose.\""),
    lore1("lore_60", "Minute Coins", "Coins stamped not with faces but with minutes. Citizens were paid in time they were allowed to keep.",
          "The vault is full. Nobody ever spent them."),
    lore1("lore_61", "The Marshal's Strongroom", "Behind the strongroom door, a single chair facing a single clock with no hands.",
          "The Marshal sat here, they say, making sure nothing in the city could ever happen again.")],
    "capital_6", "Climb back to the Courts of Silence", 13, 411)

R = "The Deep Loom"
P11 += mains("loom", 2, R, "The Weft Maze", "The Great Bobbin Hall",
    lore1("lore_62", "Maze Pattern", "The maze is a pattern, if you see it from above: a single word, woven over and over.",
          "The word is \"stay\"."),
    lore1("lore_63", "Great Bobbin", "A bobbin as tall as a house, half-wound with every colour the Loom ever used.",
          "One strand is still running off it, down into the dark, toward the Heartloom Core."),
    "the Dyer's Vats", 13, 501)
P11 += depths("loom", 2, R, ["Unravel: Slack Threads", "Unravel: The Moth-Dark", "Unravel: The First Spool"], [
    lore1("lore_64", "Slack Thread", "Threads hang slack from the ceiling, cut. Each still has a tag: a name, a date, a village.",
          "These are lives the Loom stopped holding when the Heartloom let go."),
    lore1("lore_65", "Moth-Dark Ledger", "Pell's handwriting: \"Moths will not come down here. Nothing that eats thread wants what lives in this dark.\"",
          "Below, in a different hand: \"It is not hungry. It is lonely.\""),
    lore1("lore_66", "The First Spool", "The first thread the Loom ever spun, wound on a spool of plain wood. It is short, rough, and very strong.",
          "Every kingdom starts with something small that refuses to break.")],
    "loom_6", "Climb back to the Dyer's Vats", 14, 511)

R = "The Kingdom Outside Time"
P11 += mains("outside", 3, R, "The Hall of Echoed Steps", "The Coronation Square",
    lore1("lore_67", "Echoed Steps", "Your footsteps here sound a moment after you take them, as if the hall is remembering you.",
          "Somewhere ahead, a second set of steps keeps pace. They stop when you stop."),
    lore1("lore_68", "Coronation Square", "Bunting frozen mid-flutter. A crowd frozen mid-cheer. A crown on a cushion, waiting for a head.",
          "Vaelor was crowned the same day his Queen fell ill. He never took the crown off, and never once stopped waiting."),
    "the Glass Orchard", 15, 601)
P11 += depths("outside", 3, R, ["Crypt: The Frozen Ossuary", "Crypt: Chapel of Stopped Bells", "Crypt: The Queen's Reliquary"], [
    lore1("lore_69", "Ossuary Register", "The dead of the Kingdom, listed in neat columns. The list stops on the day the hour was held.",
          "Since then, nobody has died. Nobody has done anything at all."),
    lore1("lore_70", "Stopped Bells", "Every bell in the chapel hangs mid-swing, its clapper a breath from the bronze.",
          "If time ever starts again, the first sound in the Kingdom will be all of them at once."),
    lore1("lore_71", "The Queen's Reliquary", "A reliquary holding a single strand of grey hair and a dried violet.",
          "The inscription: \"She asked him to let her go. This was the only part of her he kept.\"")],
    "outside_6", "Climb back to the Glass Orchard", 16, 611)

# ---- Finale: the Hush Below (between the Unravelling Stair and the Heart of the Still)
P11.append(corridor("outside_finale_2", "OutsideFinale2", "The Hush Below", "The Kingdom Outside Time", 3, 3, 16,
    ("outside_finale", "from_outside_finale_2", "Climb back up the Unravelling Stair"),
    ("stillness_core", "start", "Descend into the Heart of the Still"), [lore1("lore_72", "Held Breath",
        "The air here does not move. Your own breath hangs in front of you, white, and does not fade.",
        "Whatever waits below has been holding this one moment for a hundred years. It is very, very tired.")],
    ["arena", "switchback", "ring"], seed=701, theme_shift=-0.3, zone=15, height=28))
LEVELS += P11

if __name__ == "__main__":
    existing = {f"lore_{i}" for i in range(1, 13)}  # hand-written C# lore
    if INVALID:
        print("NO VALID SEED FOUND FOR:", ", ".join(INVALID))
    bad = False
    for L in LEVELS:
        errs = validate(L, existing)
        print(("OK  " if not errs else "BAD ") + L["id"] + ("" if not errs else ": " + "; ".join(errs)))
        bad |= bool(errs)
    print("lore flags total:", len(existing))
    if bad: sys.exit(1)
    if "--check" not in sys.argv:
        here = os.path.dirname(os.path.abspath(__file__))
        out = os.path.join(here, "..", "Scripts", "Levels", "LevelCatalog.Expansion.cs")
        with open(out, "w", newline="\n") as fh: fh.write(generate())
        print("wrote", os.path.normpath(out))
