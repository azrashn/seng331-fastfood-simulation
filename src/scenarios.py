"""The 3 x 3 experiment design of docs/PLAN.md (issue #10).

order takers {2, 3, 4} x drive-through share {base, 0.25, 0.50}. The total
arrival rate stays at the base value (0.4 + 0.333 = 0.733 per minute); only
its split between the two channels changes.
"""

from dataclasses import replace

from config import Config

ORDER_TAKERS = (2, 3, 4)
DRIVE_SHARES = (None, 0.25, 0.50)     # None = base split (about 45 % drive)


def scenario_name(order_takers, drive_share):
    """Folder name used by docs/event-log-format.md, e.g. ot2_drive25."""
    mix = "base" if drive_share is None else f"drive{round(drive_share * 100)}"
    return f"ot{order_takers}_{mix}"


def make_scenario(order_takers, drive_share=None, base=None):
    """One Config; everything not set by the two factors comes from `base`."""
    base = base or Config()
    changes = {
        "scenario": scenario_name(order_takers, drive_share),
        "order_takers": order_takers,
    }
    if drive_share is not None:
        if not 0 < drive_share < 1:
            raise ValueError("drive_share must be between 0 and 1")
        total = base.total_arrival_rate
        changes["walk_mean_interarrival"] = 1 / ((1 - drive_share) * total)
        changes["drive_mean_interarrival"] = 1 / (drive_share * total)
    return replace(base, **changes)


def make_scenarios(base=None):
    """All 9 scenarios. `base` must hold the base arrival split."""
    return [make_scenario(c, share, base)
            for c in ORDER_TAKERS
            for share in DRIVE_SHARES]
