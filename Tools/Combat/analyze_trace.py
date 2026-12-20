"""Summarize authoritative combat JSONL. Standard library only; no game tuning is changed."""
import argparse
from collections import Counter
import json
from pathlib import Path
import sys


def actor_key(event):
    target = event.get("target") or {}
    return (event.get("session"), target.get("instance"), target.get("life"))


def has_target(event):
    # Unity JsonUtility expands null nested classes into zero-valued objects.
    return event.get("hasTarget", bool((event.get("target") or {}).get("instance")))


def vitals(event, field):
    value = event.get(field)
    return value if event.get(field + "Available", bool(value and value.get("maxHealth", 0) > 0)) else None


def summarize(path, role="player", shooter=None):
    shots, groups, targets = {}, {}, {}
    warnings = []
    started = ended = 0
    previous_sequence = 0
    with Path(path).open(encoding="utf-8-sig") as stream:
        for number, line in enumerate(stream, 1):
            try:
                event = json.loads(line)
            except json.JSONDecodeError:
                warnings.append(f"Skipped invalid/truncated JSON at line {number}")
                continue
            if not isinstance(event, dict) or event.get("schema") != 1:
                warnings.append(f"Unsupported record at line {number}")
                continue
            sequence = event.get("sequence", 0)
            if sequence != previous_sequence + 1:
                warnings.append(f"Sequence gap at line {number}: {previous_sequence} -> {sequence}")
            previous_sequence = sequence
            kind = event.get("kind")
            key = (event.get("session"), event.get("shot"))
            if kind == "session_start":
                started += 1
            elif kind == "session_end":
                ended += 1
                if event.get("reason") == "size_limit":
                    warnings.append("Recording reached its size limit; later combat is absent")
            elif kind == "shot_begin":
                if role != "all" and event.get("role") != role:
                    continue
                if shooter and shooter not in (event.get("shooterName") or "") and shooter != str(event.get("shooter")):
                    continue
                group_key = (event.get("shooter"), event.get("weapon"))
                if group_key not in groups:
                    groups[group_key] = dict(shooter=event.get("shooter"), name=event.get("shooterName"),
                        weapon=event.get("weapon"), shots=0, completed=0, hits=0, pellets=0, landedPellets=0,
                        projectileLaunches=0, healthLost=0.0, healthDamage=0.0, armorDamage=0.0,
                        deferredDamage=0.0, kills=0, outcomes=Counter(), zones=Counter(),
                        accuracyTotal=0.0, accuracyCount=0, angleTotal=0.0, angleCount=0, deviationTotal=0.0)
                group = groups[group_key]
                group["shots"] += 1
                if "accuracy" in event:
                    group["accuracyTotal"] += event["accuracy"]
                    group["accuracyCount"] += 1
                if "spreadHalfAngleDegrees" in event and event.get("spreadModel") != "projectile_launch":
                    group["angleTotal"] += event["spreadHalfAngleDegrees"]
                    group["angleCount"] += 1
                shots[key] = dict(group=group, begin=event, hit=False, completed=False)
            shot = shots.get(key)
            group = shot["group"] if shot else None
            if kind == "shot_end" and shot:
                shot["completed"] = True
                group["completed"] += 1
                if event.get("reason") == "projectile_launched":
                    group["projectileLaunches"] += 1
                elif event.get("hitPellets", 0) > 0:
                    group["hits"] += 1
            elif kind == "pellet" and group:
                group["pellets"] += 1
                group["outcomes"][event.get("outcome", "unknown")] += 1
                group["deviationTotal"] += event.get("deviationDegrees", 0)
                if has_target(event):
                    group["landedPellets"] += 1
                    group["zones"][event.get("zone", "unknown")] += 1
            elif kind == "shot_error" and shot:
                warnings.append(f"Shot {key[1]} failed: {event.get('reason')}")

            if kind not in ("target_state", "damage", "health_tick", "restoration", "damage_ignored") or not has_target(event):
                continue
            target_key = actor_key(event)
            if target_key not in targets:
                targets[target_key] = dict(actor=event["target"], initial=vitals(event, "before") or vitals(event, "after"),
                    latest=vitals(event, "after"), selectedHealthLost=0.0, selectedArmorDamage=0.0,
                    otherHealthLost=0.0, restoredHealth=0.0, restoredArmor=0.0, firstDamage=None,
                    death=None, killingShotSelected=False, damagingShots=set())
            target = targets[target_key]
            if vitals(event, "after"):
                target["latest"] = vitals(event, "after")
            target["restoredHealth"] += event.get("restoredHealth", 0)
            target["restoredArmor"] += event.get("restoredArmor", 0)
            if kind == "damage" and group:
                for field in ("healthLost", "healthDamage", "armorDamage", "deferredDamage"):
                    group[field] += event.get(field, 0)
                target["selectedHealthLost"] += event.get("healthLost", 0)
                target["selectedArmorDamage"] += event.get("armorDamage", 0)
                target["damagingShots"].add(key)
                if target["firstDamage"] is None:
                    target["firstDamage"] = event.get("time", 0)
                if event.get("killed"):
                    group["kills"] += 1
            else:
                target["otherHealthLost"] += event.get("healthLost", 0)
            if event.get("killed"):
                target["death"] = event.get("time", 0)
                target["killingShotSelected"] = group is not None

    if not started:
        warnings.append("Session header missing")
    if started > ended:
        warnings.append("No session_end: recording is still running or was interrupted")
    for shot in shots.values():
        if not shot["completed"]:
            warnings.append(f"Unfinished shot from {shot['begin'].get('shooterName')}")
    if not groups:
        warnings.append("No matching shots; use --role all to include AI/standalone shooters")
    output_groups = []
    for group in groups.values():
        bullets = group["completed"] - group["projectileLaunches"]
        group["bulletShells"] = bullets
        group["shellHitRate"] = group["hits"] / bullets if bullets else None
        group["pelletHitRate"] = group["landedPellets"] / group["pellets"] if group["pellets"] else None
        angles, count = group.pop("angleTotal"), group.pop("angleCount")
        group["meanSpreadHalfAngleDegrees"] = angles / count if count else None
        legacy, count = group.pop("accuracyTotal"), group.pop("accuracyCount")
        if count:
            group["meanAccuracy"] = legacy / count
        group["meanDeviationDegrees"] = group.pop("deviationTotal") / group["pellets"] if group["pellets"] else None
        output_groups.append(group)
    engaged = []
    for target in targets.values():
        if not target["damagingShots"]:
            continue
        target["damagingShots"] = len(target["damagingShots"])
        target["firstDamageToDeathSeconds"] = (target["death"] - target["firstDamage"]
            if target["death"] is not None else None)
        engaged.append(target)
    return dict(file=str(path), role=role, groups=output_groups, targets=engaged, warnings=warnings)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("log", nargs="?", type=Path, help="Defaults to the newest Logs/CombatTrace/*.jsonl")
    parser.add_argument("--role", default="player", help="player (default), actor, or all")
    parser.add_argument("--shooter", help="Shooter instance ID or case-sensitive name substring")
    parser.add_argument("--json", action="store_true", help="Print machine-readable summary")
    args = parser.parse_args()
    path = args.log
    if path is None:
        directory = Path(__file__).resolve().parents[2] / "Logs/CombatTrace"
        files = list(directory.glob("*.jsonl"))
        if not files:
            parser.error(f"No combat logs yet: {directory}. Run a Play-mode test first.")
        path = max(files, key=lambda p: p.stat().st_mtime_ns)
    try:
        result = summarize(path, args.role, args.shooter)
    except OSError as exc:
        parser.error(str(exc))
    if args.json:
        print(json.dumps(result, ensure_ascii=False, indent=2))
        return
    print(f"Log: {path}\nShooter role: {args.role}")
    for group in result["groups"]:
        rate = group["shellHitRate"]
        rate_text = f"{rate:.1%}" if rate is not None else "n/a (projectiles)"
        print(f"\n{group['name']} [{group['shooter']}] / {group['weapon']}: "
              f"{group['completed']} shots, shell hit rate {rate_text}, "
              f"{group['landedPellets']}/{group['pellets']} pellets selected a target")
        if group["meanSpreadHalfAngleDegrees"] is not None:
            print(f"  Mean spread half-angle {group['meanSpreadHalfAngleDegrees']:.2f} degrees")
        print(f"  HP lost {group['healthLost']:.2f}, armor lost {group['armorDamage']:.2f}, "
              f"deferred {group['deferredDamage']:.2f}, direct kills {group['kills']}")
        print(f"  Outcomes: {dict(group['outcomes'])}; zones: {dict(group['zones'])}")
    for target in result["targets"]:
        actor = target["actor"]
        vitals = target["latest"] or {}
        elapsed = target["firstDamageToDeathSeconds"]
        duration = f"{elapsed:.2f}s from first damage to death" if elapsed is not None else "no recorded death"
        print(f"\nTarget {actor['name']} [{actor['instance']}:{actor['life']}]: "
              f"{target['damagingShots']} damaging shots, {duration}")
        print(f"  HP {vitals.get('health', '?')}, armor {vitals.get('armor', '?')}, "
              f"healed {target['restoredHealth']:.2f}, other/periodic HP loss {target['otherHealthLost']:.2f}")
    for warning in result["warnings"]:
        print(f"WARNING: {warning}", file=sys.stderr)


if __name__ == "__main__":
    main()
