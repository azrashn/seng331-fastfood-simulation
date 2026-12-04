"""Tests of the customer processes and metrics (issue #11)."""

import csv
import json

import pytest

from config import Config
from metrics import STATE_VARIABLES, time_average
from model import Restaurant, run
from scenarios import make_scenario, make_scenarios
from validate_event_log import HEADER, validate

SCENARIOS = make_scenarios()


@pytest.fixture(scope="module")
def base_run():
    return run(Config(), seed=42)


def finished(result, key):
    return [c for c in result["customers"] if c[key] is not None]


# ---------------------------------------------------------------- processes

def test_arrivals_and_service_times_identical_across_order_taker_scenarios():
    a = run(make_scenario(2), seed=5)
    b = run(make_scenario(3), seed=5)
    for key in ("customer_id", "channel", "arrival", "order_time", "fulfill_time"):
        assert [c[key] for c in a["customers"]] == [c[key] for c in b["customers"]]
    # the scenarios themselves do differ
    assert a["events"] != b["events"]


@pytest.mark.parametrize("config", SCENARIOS, ids=lambda s: s.scenario)
def test_customer_times_are_consistent(config):
    result = run(config, seed=3)
    assert len(finished(result, "fulfill_end")) > 100
    for c in result["customers"]:
        assert 1 <= c["order_time"] <= 3 and c["fulfill_time"] >= 0
        if c["order_start"] is not None:
            assert c["arrival"] <= c["order_start"]
        if c["order_end"] is not None:
            assert c["order_start"] < c["order_end"]
            assert c["order_end"] - c["order_start"] == pytest.approx(c["order_time"])
        if c["fulfill_start"] is not None:
            assert c["order_end"] <= c["fulfill_start"]
        if c["fulfill_end"] is not None:
            # equal only if the normal draw was negative and clipped to 0
            assert c["fulfill_start"] <= c["fulfill_end"]
            assert (c["fulfill_start"] < c["fulfill_end"]) == (c["fulfill_time"] > 0)
            assert (c["fulfill_end"] - c["fulfill_start"]
                    == pytest.approx(c["fulfill_time"]))


def test_state_trace_is_consistent(base_run):
    state, capacity = base_run["state"], {"B_order": 3, "B_walk": 2, "B_drive": 2}
    assert set(state) == set(STATE_VARIABLES)
    for name, history in state.items():
        times, values = zip(*history)
        assert history[0] == (0.0, 0)
        assert list(times) == sorted(times)
        assert all(0 <= v <= capacity.get(name, v) for v in values)
        assert all(abs(b - a) == 1 for a, b in zip(values, values[1:]))
    # L = sum of all queues and busy servers, once each instant is over
    final = {name: dict(history) for name, history in state.items()}
    current = dict.fromkeys(STATE_VARIABLES, 0)
    for t in sorted({t for history in final.values() for t in history}):
        for name in STATE_VARIABLES:
            current[name] = final[name].get(t, current[name])
        assert current["L"] == sum(v for n, v in current.items() if n != "L")


# ---------------------------------------------------------------- event order

@pytest.mark.parametrize("pool, event", [
    ("order_takers", "ORDER_END"),
    ("walk_staff", "FULFILL_END"),
    ("drive_staff", "FULFILL_END"),
])
def test_end_row_is_written_before_server_is_released(pool, event):
    restaurant = Restaurant(Config(), seed=42)
    resource = getattr(restaurant, pool)
    release, last_rows = resource.release, []

    def spy(request):
        last_rows.append(dict(restaurant.events[-1]))
        return release(request)

    resource.release = spy
    result = restaurant.simulate()

    ends = [e for e in result["events"] if e["event"] == event]
    if pool != "order_takers":
        channel = pool.split("_")[0].upper()
        ends = [e for e in ends if e["channel"] == channel]
    assert ends and last_rows == ends


@pytest.mark.parametrize("config", SCENARIOS, ids=lambda s: s.scenario)
def test_event_log_passes_validator(tmp_path, config):
    result = run(config, seed=11)
    meta = {
        "scenario": config.scenario, "seed": result["seed"],
        "sim_length_min": config.sim_length_min, "warmup_min": config.warmup_min,
        "order_takers": config.order_takers, "walk_staff": config.walk_staff,
        "drive_staff": config.drive_staff,
        "walk_mean_interarrival": config.walk_mean_interarrival,
        "drive_mean_interarrival": config.drive_mean_interarrival,
    }
    (tmp_path / "meta.json").write_text(json.dumps(meta), encoding="utf-8")
    with open(tmp_path / "events.csv", "w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=HEADER)
        writer.writeheader()
        writer.writerows(result["events"])
    assert validate(tmp_path) == []


def test_end_precedes_next_start_on_the_same_server(base_run):
    serving, ended_at, handovers = {}, {}, set()
    for e in base_run["events"]:
        if e["event"] == "ARRIVE":
            continue
        stage, edge = e["event"].split("_")
        key = (stage if stage == "ORDER" else e["channel"], e["server_id"])
        if edge == "START":
            assert key not in serving
            serving[key] = e["customer_id"]
            if ended_at.get(key) == e["time"]:
                handovers.add(key[0])
        else:
            assert serving.pop(key) == e["customer_id"]
            ended_at[key] = e["time"]
    # same-time handovers really occur, so the order above was put to the test
    assert handovers == {"ORDER", "WALK", "DRIVE"}


# ---------------------------------------------------------------- by hand

class Scripted:
    """Stands in for RandomStreams: arrivals and service times given by hand."""

    def __init__(self):
        self.walk = iter([1.0, 1.0, 1e9])          # walk-ins at t = 1 and 2
        self.drive = iter([3.5, 1e9])              # one car at t = 3.5
        self.order = iter([2.0, 2.0, 1.0])
        self.fulfill = iter([5.0, 5.0, 4.0])

    def walk_interarrival(self, config):
        return next(self.walk)

    def drive_interarrival(self, config):
        return next(self.drive)

    def order_time(self, config):
        return next(self.order)

    def fulfill_time(self, config):
        return next(self.fulfill)


def by_hand(sim_length=20, warmup=0):
    """One server of each kind.

    customer     arrival  order    fulfillment
    1 (walk)     1        1 - 3    3 - 8
    2 (walk)     2        3 - 5    8 - 13
    3 (drive)    3.5      5 - 6    6 - 10
    """
    restaurant = Restaurant(Config(
        order_takers=1, walk_staff=1, drive_staff=1,
        sim_length_min=sim_length, warmup_min=warmup))
    restaurant.rng = Scripted()
    return restaurant.simulate()


def test_hand_computed_times():
    rows = [tuple(c[k] for k in ("arrival", "order_start", "order_end",
                                 "fulfill_start", "fulfill_end"))
            for c in by_hand()["customers"]]
    assert rows == [(1, 1, 3, 3, 8), (2, 3, 5, 8, 13), (3.5, 5, 6, 6, 10)]


def test_hand_computed_metrics():
    assert by_hand()["metrics"] == pytest.approx({
        "delay_order": 2.5 / 3, "delay_walk": 1.5, "delay_drive": 0.0,
        "system_time_walk": 9.0, "system_time_drive": 6.5,
        "n_walk": 2, "n_drive": 1,
        "n_unfinished_walk": 0, "n_unfinished_drive": 0,
        "avg_Q_order": 2.5 / 20, "avg_Q_walk": 3 / 20, "avg_Q_drive": 0.0,
        "avg_L": 24.5 / 20,
        "util_order": 5 / 20, "util_walk": 10 / 20, "util_drive": 4 / 20,
    })


def test_customers_arriving_before_warmup_are_not_counted():
    m = by_hand(warmup=2.5)["metrics"]
    assert (m["n_walk"], m["n_drive"]) == (0, 1)
    assert m["delay_order"] == 1.5           # customer 3 only
    assert m["delay_walk"] is None and m["system_time_walk"] is None


def test_time_averages_start_at_warmup():
    m = by_hand(warmup=4)["metrics"]         # window [4, 20]
    assert (m["n_walk"], m["n_drive"]) == (0, 0)
    assert m["avg_Q_order"] == pytest.approx(1 / 16)
    assert m["avg_Q_walk"] == pytest.approx(3 / 16)
    assert m["avg_L"] == pytest.approx(19 / 16)
    assert m["util_order"] == pytest.approx(2 / 16)
    assert m["util_walk"] == pytest.approx(9 / 16)
    assert m["util_drive"] == pytest.approx(4 / 16)


def test_unfinished_customers_only_enter_time_averages():
    result = by_hand(sim_length=12)          # customer 2 is still being served
    m = result["metrics"]
    assert result["customers"][1]["fulfill_end"] is None
    assert (m["n_walk"], m["n_drive"]) == (1, 1)
    assert (m["delay_walk"], m["system_time_walk"]) == (0.0, 7.0)
    assert m["avg_L"] == pytest.approx((7 + 10 + 6.5) / 12)


@pytest.mark.parametrize("sim_length, warmup, unfinished", [
    (20, 0, (0, 0)),
    (12, 0, (1, 0)),        # customer 2 (walk) still being served
    (7, 0, (2, 1)),         # nobody has left yet
    (7, 1.5, (1, 1)),       # customer 1 arrived before the warm-up
])
def test_unfinished_customers_are_counted_per_channel(sim_length, warmup, unfinished):
    m = by_hand(sim_length=sim_length, warmup=warmup)["metrics"]
    assert (m["n_unfinished_walk"], m["n_unfinished_drive"]) == unfinished


@pytest.mark.parametrize("config", SCENARIOS, ids=lambda s: s.scenario)
def test_finished_and_unfinished_add_up_to_arrivals(config):
    result = run(config, seed=3)
    m = result["metrics"]
    for channel, key in (("WALK", "walk"), ("DRIVE", "drive")):
        arrived = [c for c in result["customers"]
                   if c["channel"] == channel and c["arrival"] >= config.warmup_min]
        assert m[f"n_{key}"] + m[f"n_unfinished_{key}"] == len(arrived)


def test_zero_fulfillment_time_logs_start_before_end():
    restaurant = Restaurant(Config(sim_length_min=20, warmup_min=0))
    restaurant.rng = Scripted()
    restaurant.rng.fulfill = iter([0.0, 0.0, 0.0])
    events = restaurant.simulate()["events"]
    first = [(e["time"], e["event"]) for e in events if e["customer_id"] == 1]
    assert first[-2:] == [(3, "FULFILL_START"), (3, "FULFILL_END")]


def test_time_average():
    history = [(0, 0), (2, 3), (4, 1)]
    assert time_average(history, 0, 10) == pytest.approx((6 + 6) / 10)
    assert time_average(history, 3, 5) == pytest.approx((3 + 1) / 2)
    assert time_average(history, 6, 8) == 1


# ---------------------------------------------------------------- run()

def test_run_returns_the_documented_dict(base_run):
    assert set(base_run) == {
        "scenario", "seed", "metrics", "customers", "state", "events"}
    assert (base_run["scenario"], base_run["seed"]) == ("ot3_base", 42)
    assert all(e["time"] <= 480 for e in base_run["events"])
    assert any(e["time"] < 60 for e in base_run["events"])   # warm-up is logged


def test_same_seed_gives_same_dict(base_run):
    assert run(Config(), seed=42) == base_run
    assert run(Config(), seed=43) != base_run
