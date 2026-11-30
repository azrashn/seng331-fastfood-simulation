"""Check an events.csv + meta.json pair against docs/event-log-format.md (#3).

Usage:  python src/validate_event_log.py <folder containing events.csv and meta.json>
Exit code 0 = valid, 1 = problems found (each printed on its own line).

Checks:
- header, column types, channel and event names, server_id range
- rows sorted by time (ties allowed)
- each customer follows ARRIVE -> ORDER_START -> ORDER_END -> FULFILL_START
  -> FULFILL_END with non-decreasing times; customers still in the system
  when the run ends may have an incomplete sequence
- no server serves two customers at once
- FIFO: ORDER_START order == ARRIVE order; per channel, FULFILL_START order
  == ORDER_END order
"""

import csv
import json
import sys
from pathlib import Path

HEADER = ["time", "customer_id", "channel", "event", "server_id"]
SEQUENCE = ["ARRIVE", "ORDER_START", "ORDER_END", "FULFILL_START", "FULFILL_END"]
CHANNELS = {"WALK", "DRIVE"}
META_KEYS = {
    "scenario", "seed", "sim_length_min", "warmup_min", "order_takers",
    "walk_servers", "drive_servers", "walk_mean_interarrival",
    "drive_mean_interarrival",
}


def validate(folder):
    folder = Path(folder)
    errors = []
    err = errors.append

    meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
    missing = META_KEYS - meta.keys()
    if missing:
        err(f"meta.json: missing keys {sorted(missing)}")
        return errors
    limits = {
        "ORDER": meta["order_takers"],
        "WALK": meta["walk_servers"],
        "DRIVE": meta["drive_servers"],
    }

    with open(folder / "events.csv", newline="", encoding="utf-8") as f:
        rows = list(csv.reader(f))
    if not rows or rows[0] != HEADER:
        err(f"header must be {','.join(HEADER)}")
        return errors

    prev_time = float("-inf")
    progress = {}   # customer -> (channel, index of last event, last time)
    busy = {}       # (pool, server) -> customer
    arrive_order, order_start_order = [], []
    order_end_order = {"WALK": [], "DRIVE": []}
    fulfill_start_order = {"WALK": [], "DRIVE": []}

    for n, row in enumerate(rows[1:], start=2):
        where = f"line {n}"
        if len(row) != 5:
            err(f"{where}: expected 5 columns, got {len(row)}")
            continue
        try:
            t, cid, ch, ev, sid = float(row[0]), int(row[1]), row[2], row[3], int(row[4])
        except ValueError:
            err(f"{where}: bad number in {row}")
            continue
        if ch not in CHANNELS:
            err(f"{where}: unknown channel {ch!r}")
            continue
        if ev not in SEQUENCE:
            err(f"{where}: unknown event {ev!r}")
            continue
        if t < prev_time:
            err(f"{where}: time {t} is before previous row ({prev_time})")
        prev_time = t
        if t > meta["sim_length_min"]:
            err(f"{where}: time {t} is after sim_length_min")

        # per-customer sequence
        step = SEQUENCE.index(ev)
        if cid in progress:
            pch, pstep, ptime = progress[cid]
            if pch != ch:
                err(f"{where}: customer {cid} changed channel")
            if step != pstep + 1:
                err(f"{where}: customer {cid} {ev} after {SEQUENCE[pstep]}")
            if t < ptime:
                err(f"{where}: customer {cid} time goes backwards")
        elif step != 0:
            err(f"{where}: customer {cid} starts with {ev}, not ARRIVE")
        progress[cid] = (ch, step, t)

        # server ids and occupancy
        if ev == "ARRIVE":
            if sid != -1:
                err(f"{where}: ARRIVE must have server_id -1")
            arrive_order.append(cid)
            continue
        pool = "ORDER" if ev.startswith("ORDER") else ch
        if not 0 <= sid < limits[pool]:
            err(f"{where}: server_id {sid} out of range for {pool} (0..{limits[pool] - 1})")
        key = (pool, sid)
        if ev.endswith("_START"):
            if key in busy:
                err(f"{where}: {pool} server {sid} already serving customer {busy[key]}")
            busy[key] = cid
            if ev == "ORDER_START":
                order_start_order.append(cid)
            else:
                fulfill_start_order[ch].append(cid)
        else:
            if busy.get(key) != cid:
                err(f"{where}: {ev} for customer {cid} but {pool} server {sid} is not serving them")
            busy.pop(key, None)
            if ev == "ORDER_END":
                order_end_order[ch].append(cid)

    # FIFO: starts must follow queue entry order (prefix, since the run may end)
    if order_start_order != arrive_order[: len(order_start_order)]:
        err("order queue is not FIFO: ORDER_START order differs from ARRIVE order")
    for ch in CHANNELS:
        s, e = fulfill_start_order[ch], order_end_order[ch]
        if s != e[: len(s)]:
            err(f"{ch} fulfillment queue is not FIFO")

    return errors


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    problems = validate(sys.argv[1])
    for p in problems:
        print(p)
    print("OK" if not problems else f"{len(problems)} problem(s)")
    sys.exit(1 if problems else 0)
