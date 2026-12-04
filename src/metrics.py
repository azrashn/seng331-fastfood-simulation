"""State trace and output measures of the fast-food model (issue #11).

State variable names are those of docs/event-graph.md; L is the number of
customers in the system.

Warm-up and end of shift (docs/assumptions.md, sections 6 and 7):
- customer averages use customers who arrived at or after the warm-up and left
  the system before the end of the run; those who arrived after the warm-up
  and are still there are only counted (n_unfinished_walk / _drive);
- time averages are taken over [warmup, sim_length], whoever is in the system.
"""

STATE_VARIABLES = (
    "Q_order", "B_order", "Q_walk", "B_walk", "Q_drive", "B_drive", "L")


class StateTrace:
    """Current value of every state variable and its (time, value) history."""

    def __init__(self, env):
        self.env = env
        self.value = {name: 0 for name in STATE_VARIABLES}
        self.history = {name: [(float(env.now), 0)] for name in STATE_VARIABLES}

    def change(self, name, delta):
        self.value[name] += delta
        self.history[name].append((float(self.env.now), self.value[name]))


def time_average(history, start, end):
    """Time average over [start, end] of a piecewise constant (time, value) list."""
    area = 0.0
    following = history[1:] + [(end, None)]
    for (t, value), (t_next, _) in zip(history, following):
        width = min(t_next, end) - max(t, start)
        if width > 0:
            area += value * width
    return area / (end - start)


def _mean(values):
    return sum(values) / len(values) if values else None


def summarize(config, customers, history):
    """Output measures of one run. A mean over no customers is None."""
    arrived = [c for c in customers if c["arrival"] >= config.warmup_min]
    counted = [c for c in arrived if c["fulfill_end"] is not None]
    by_channel = {ch: [c for c in counted if c["channel"] == ch]
                  for ch in ("WALK", "DRIVE")}

    def average(name):
        return time_average(history[name], config.warmup_min, config.sim_length_min)

    out = {
        # mean delay in each queue
        "delay_order": _mean([c["order_start"] - c["arrival"] for c in counted]),
    }
    for ch, key in (("WALK", "walk"), ("DRIVE", "drive")):
        group = by_channel[ch]
        out[f"delay_{key}"] = _mean(
            [c["fulfill_start"] - c["order_end"] for c in group])
        out[f"system_time_{key}"] = _mean(
            [c["fulfill_end"] - c["arrival"] for c in group])
        out[f"n_{key}"] = len(group)
        # still in the system at the end: left out of the means above
        out[f"n_unfinished_{key}"] = sum(
            c["channel"] == ch and c["fulfill_end"] is None for c in arrived)
    # time-average numbers
    for name in ("Q_order", "Q_walk", "Q_drive", "L"):
        out[f"avg_{name}"] = average(name)
    # utilization of each service point
    out["util_order"] = average("B_order") / config.order_takers
    out["util_walk"] = average("B_walk") / config.walk_staff
    out["util_drive"] = average("B_drive") / config.drive_staff
    return out
