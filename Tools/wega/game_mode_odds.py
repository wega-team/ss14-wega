#!/usr/bin/env python3
import argparse
import random
import sys
import tomllib
from collections import Counter, defaultdict
from functools import lru_cache
from pathlib import Path

import yaml

EMPTY = ((), frozenset(), False)


class TolerantLoader(getattr(yaml, "CSafeLoader", yaml.SafeLoader)):
    pass


def _any_tag(loader, suffix, node):
    if isinstance(node, yaml.MappingNode):
        return loader.construct_mapping(node, deep=True)
    if isinstance(node, yaml.SequenceNode):
        return loader.construct_sequence(node, deep=True)
    return loader.construct_scalar(node)


TolerantLoader.add_multi_constructor("!", _any_tag)


def find_root(start):
    for p in [start, *start.parents]:
        if (p / "Resources" / "Prototypes").is_dir():
            return p
    return None


class Protos:
    def __init__(self, root):
        self.entities = {}
        self.presets = {}
        self.weights = {}
        self.failed = []
        for f in sorted((root / "Resources" / "Prototypes").rglob("*.yml")):
            try:
                text = f.read_text(encoding="utf-8-sig")
                if "Rule" not in text and "gamePreset" not in text and "weightedRandom" not in text:
                    continue
                data = yaml.load(text, Loader=TolerantLoader)
            except Exception:
                self.failed.append(f)
                continue
            if not isinstance(data, list):
                continue
            for x in data:
                if not isinstance(x, dict) or not isinstance(x.get("id"), str):
                    continue
                kind = x.get("type")
                if kind == "entity":
                    self.entities[x["id"]] = x
                elif kind == "gamePreset":
                    self.presets[x["id"]] = x
                elif kind == "weightedRandom":
                    self.weights[x["id"]] = x.get("weights") or {}

    def parents(self, eid):
        p = self.entities.get(eid, {}).get("parent")
        if p is None:
            return []
        return [p] if isinstance(p, str) else list(p)

    def comp(self, eid, ctype, _depth=0):
        if _depth > 32 or eid not in self.entities:
            return None
        merged = None
        for parent in self.parents(eid):
            c = self.comp(parent, ctype, _depth + 1)
            if c is not None:
                merged = {**(merged or {}), **c}
        for c in self.entities[eid].get("components") or []:
            if isinstance(c, dict) and c.get("type") == ctype:
                merged = {**(merged or {}), **c}
        return merged

    def rule_min(self, eid):
        return int((self.comp(eid, "GameRule") or {}).get("minPlayers", 0))

    def rule_cancels(self, eid):
        v = (self.comp(eid, "GameRule") or {}).get("cancelPresetOnTooFewPlayers", True)
        return v if isinstance(v, bool) else str(v).lower() == "true"

    def is_antag(self, eid):
        return self.comp(eid, "AntagSelection") is not None

    def preset_min(self, pid):
        p = self.presets[pid]
        mins = [int(p.get("minPlayers") or 0)]
        mins += [self.rule_min(r) for r in p.get("rules") or [] if r in self.entities]
        return max(mins)

    def resolve_preset(self, name):
        if name in self.presets:
            return name
        low = name.lower()
        for pid, p in self.presets.items():
            if pid.lower() == low or low in [str(a).lower() for a in p.get("alias") or []]:
                return pid
        return None


def combine(a, b):
    out = defaultdict(float)
    for (c1, s1, x1), p1 in a.items():
        for (c2, s2, x2), p2 in b.items():
            out[(c1 + c2, s1 | s2, x1 or x2)] += p1 * p2
    return dict(out)


def mix(parts):
    out = defaultdict(float)
    for w, d in parts:
        if w <= 0:
            continue
        for k, p in d.items():
            out[k] += w * p
    return dict(out)


def tag(d, preset_id):
    return {((preset_id,) + c, s, x): p for (c, s, x), p in d.items()}


class Model:
    def __init__(self, protos, players, ignored, secret_weights):
        self.p = protos
        self.players = players
        self.ignored = set(ignored)
        self.secret_weights = secret_weights
        self.rule = lru_cache(maxsize=None)(self._rule)

    def secret_choice(self, weights_id):
        table = self.p.weights.get(weights_id)
        if table is None:
            print(f"[!] нет weightedRandom '{weights_id}'", file=sys.stderr)
            return {EMPTY: 1.0}
        eligible = {k: float(v) for k, v in table.items()
                    if k in self.p.presets and self.p.preset_min(k) <= self.players}
        total = sum(eligible.values())
        if total <= 0:
            return {EMPTY: 1.0}
        return mix([(w / total, tag(self.preset(k), k)) for k, w in eligible.items()])

    def preset(self, pid):
        d = {EMPTY: 1.0}
        for r in self.p.presets[pid].get("rules") or []:
            d = combine(d, self.rule(r))
        return d

    def _rule(self, rid):
        if rid in self.ignored or rid not in self.p.entities:
            return {EMPTY: 1.0}

        if self.players < self.p.rule_min(rid):
            base = ((), frozenset(), True) if self.p.rule_cancels(rid) else EMPTY
        else:
            base = ((), frozenset({rid}) if self.p.is_antag(rid) else frozenset(), False)
        d = {base: 1.0}

        sub = self.p.comp(rid, "SubGamemodes")
        if sub:
            groups = defaultdict(list)
            for e in sub.get("rules") or []:
                if not isinstance(e, dict):
                    continue
                if e.get("orGroup"):
                    groups[e["orGroup"]].append(e)
                    continue
                prob = float(e.get("prob", 1))
                child = self.rule(e["id"]) if e.get("id") else {EMPTY: 1.0}
                d = combine(d, mix([(prob, child), (1 - prob, {EMPTY: 1.0})]))
            for entries in groups.values():
                total = sum(float(e.get("prob", 1)) for e in entries)
                d = combine(d, mix([(float(e.get("prob", 1)) / total,
                                     self.rule(e["id"]) if e.get("id") else {EMPTY: 1.0})
                                    for e in entries]))

        if self.p.comp(rid, "SecretRule") is not None:
            d = combine(d, self.secret_choice(self.secret_weights))
        sub_secret = self.p.comp(rid, "SubSecretRule")
        if sub_secret is not None:
            d = combine(d, self.secret_choice(sub_secret.get("secret", "WegaSecretDefault")))

        return d


def read_game_cvars(path):
    try:
        with open(path, "rb") as f:
            return tomllib.load(f).get("game", {})
    except FileNotFoundError:
        print(f"[!] нет конфига {path}, беру дефолты движка", file=sys.stderr)
    except tomllib.TOMLDecodeError as e:
        print(f"[!] не распарсился {path}: {e}", file=sys.stderr)
    return {}


def family(rid):
    return rid[3:] if rid.startswith("Sub") and len(rid) > 3 and rid[3].isupper() else rid


def print_counts(title, counter):
    if not counter:
        return
    print(f"\n{title}")
    w = max(len(k) for k in counter)
    for k, v in counter.most_common():
        print(f"  {k:<{w}}  {v}")


def main():
    ap = argparse.ArgumentParser(
        description="Разыгрывает N раундов пресета по текущим прототипам репо и считает, что сколько раз выпало.")
    ap.add_argument("players", type=int, nargs="?", help="готовых игроков")
    ap.add_argument("rounds", type=int, nargs="?", help="сколько раундов разыграть")
    ap.add_argument("preset", nargs="?", default="SecretLarge",
                    help="id или alias пресета (по умолчанию SecretLarge)")
    ap.add_argument("-c", "--config", default="Resources/ConfigPresets/Wega/wega.toml",
                    help="конфиг сервера, откуда брать cvar'ы game.* (путь от корня репо)")
    ap.add_argument("-i", "--ignore", default=None,
                    help="переопределить game.ignoredpresets: правила через запятую")
    ap.add_argument("-s", "--secret-weights", default=None,
                    help="переопределить game.secret_weight_prototype для обычного Secret")
    ap.add_argument("--seed", type=int, default=None, help="сид, чтобы повторить тот же прогон")
    ap.add_argument("--root", type=Path, default=None, help="корень репо")
    ap.add_argument("--list", action="store_true", help="вывести пресеты и выйти")
    args = ap.parse_args()

    root = args.root or find_root(Path(__file__).resolve().parent) or find_root(Path.cwd())
    if root is None:
        sys.exit("Не нашёл Resources/Prototypes, укажи --root")
    protos = Protos(root)
    if protos.failed:
        print(f"[!] не распарсилось файлов: {len(protos.failed)}", file=sys.stderr)

    if args.list:
        for pid in sorted(protos.presets):
            p = protos.presets[pid]
            vote = "vote" if p.get("showInVote") else "    "
            print(f"  {pid:<28} {vote}  min {protos.preset_min(pid):>3}")
        return

    if args.players is None or args.rounds is None:
        ap.error("нужно: <игроков> <раундов> [пресет]")

    pid = protos.resolve_preset(args.preset)
    if pid is None:
        sys.exit(f"Пресет '{args.preset}' не найден, см. --list")

    cvars = read_game_cvars(root / args.config)
    ignore_raw = args.ignore if args.ignore is not None else str(cvars.get("ignoredpresets", ""))
    ignored = [x.strip() for x in ignore_raw.split(",") if x.strip()]
    secret_weights = args.secret_weights or cvars.get("secret_weight_prototype", "Secret")
    dist = Model(protos, args.players, ignored, secret_weights).preset(pid)
    outcomes = list(dist.keys())
    rolls = random.Random(args.seed).choices(outcomes, weights=[dist[o] for o in outcomes], k=args.rounds)

    modes = Counter()
    antags = Counter()
    cancelled = 0
    for chosen, started, cancel in rolls:
        if cancel:
            cancelled += 1
            continue
        if chosen:
            modes[" → ".join(chosen)] += 1
        for f in {family(r) for r in started if not r.startswith("Dummy")}:
            antags[f] += 1

    print(f"{pid}, {args.players} игроков, {args.rounds} раундов")
    if ignored:
        print(f"Игнор: {', '.join(ignored)}")
    if cancelled:
        print(f"\nОтмена старта (fallback): {cancelled}")
    print_counts("Режим:", modes)
    print_counts("Антаги:", antags)


if __name__ == "__main__":
    main()
