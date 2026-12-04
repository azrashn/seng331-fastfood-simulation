"""Tests of the SimPy skeleton (issue #10).  Run:  python -m pytest tests"""

import numpy as np
import pytest

from config import Config
from model import Restaurant
from rng import STREAMS, RandomStreams
from scenarios import make_scenarios

SCENARIOS = make_scenarios()
BY_NAME = {s.scenario: s for s in SCENARIOS}
TOTAL_RATE = 1 / 2.5 + 1 / 3.0


def draws(streams, name, n=20):
    return getattr(streams, name).random(n)


def test_base_config_matches_plan():
    c = Config()
    assert (c.order_takers, c.walk_staff, c.drive_staff) == (3, 2, 2)
    assert (c.walk_mean_interarrival, c.drive_mean_interarrival) == (2.5, 3.0)
    assert (c.order_min, c.order_mode, c.order_max) == (1, 2, 3)
    assert (c.fulfill_mean, c.fulfill_std) == (5, 1.5)
    assert (c.sim_length_min, c.warmup_min) == (480, 60)


def test_nine_distinct_scenarios():
    assert len(SCENARIOS) == 9
    assert set(BY_NAME) == {
        f"ot{c}_{mix}" for c in (2, 3, 4) for mix in ("base", "drive25", "drive50")
    }
    for name, s in BY_NAME.items():
        assert name.startswith(f"ot{s.order_takers}_")


@pytest.mark.parametrize("config", SCENARIOS, ids=lambda s: s.scenario)
def test_total_arrival_rate_is_constant(config):
    assert config.total_arrival_rate == pytest.approx(TOTAL_RATE)
    assert round(config.total_arrival_rate, 3) == 0.733


@pytest.mark.parametrize("order_takers", (2, 3, 4))
@pytest.mark.parametrize("mix, walk, drive, share", [
    ("base", 2.50, 3.00, 0.4545),
    ("drive25", 1.82, 5.45, 0.25),
    ("drive50", 2.73, 2.73, 0.50),
])
def test_interarrival_means_match_plan_table(order_takers, mix, walk, drive, share):
    s = BY_NAME[f"ot{order_takers}_{mix}"]
    assert round(s.walk_mean_interarrival, 2) == walk
    assert round(s.drive_mean_interarrival, 2) == drive
    assert s.drive_share == pytest.approx(share, abs=1e-4)


def test_scenarios_keep_settings_of_base():
    for s in make_scenarios(Config(seed=7, sim_length_min=600, warmup_min=90)):
        assert (s.seed, s.sim_length_min, s.warmup_min) == (7, 600, 90)


@pytest.mark.parametrize("config", SCENARIOS, ids=lambda s: s.scenario)
def test_resource_capacities(config):
    r = Restaurant(config)
    assert r.order_takers.capacity == config.order_takers
    assert r.walk_staff.capacity == 2
    assert r.drive_staff.capacity == 2


def test_resource_capacities_follow_config():
    r = Restaurant(Config(order_takers=5, walk_staff=3, drive_staff=1))
    assert (r.order_takers.capacity, r.walk_staff.capacity,
            r.drive_staff.capacity) == (5, 3, 1)


def test_run_advances_clock_to_end_of_shift():
    r = Restaurant(Config())
    r.simulate()
    assert r.env.now == 480


def test_same_seed_gives_same_output():
    a, b = Restaurant(Config(seed=123)), Restaurant(Config(seed=123))
    for name in STREAMS:
        np.testing.assert_array_equal(draws(a.rng, name), draws(b.rng, name))


def test_seed_argument_overrides_config():
    r = Restaurant(Config(seed=1), seed=2)
    assert r.seed == 2
    np.testing.assert_array_equal(
        draws(r.rng, "order"), draws(RandomStreams(2), "order"))


def test_different_seeds_give_different_output():
    for name in STREAMS:
        assert not np.array_equal(
            draws(RandomStreams(1), name), draws(RandomStreams(2), name))


def test_streams_differ_from_each_other():
    streams = RandomStreams(42)
    first = {tuple(draws(streams, name)) for name in STREAMS}
    assert len(first) == len(STREAMS)


@pytest.mark.parametrize("busy", STREAMS)
def test_draws_from_one_stream_do_not_shift_others(busy):
    quiet, noisy = RandomStreams(42), RandomStreams(42)
    draws(noisy, busy, 1000)
    for name in STREAMS:
        if name != busy:
            np.testing.assert_array_equal(draws(quiet, name), draws(noisy, name))


def test_samplers_respect_distribution_bounds():
    config, streams = Config(), RandomStreams(42)
    order = [streams.order_time(config) for _ in range(1000)]
    assert 1 <= min(order) and max(order) <= 3
    assert streams.walk_interarrival(config) > 0
    assert streams.drive_interarrival(config) > 0


def test_negative_fulfillment_time_is_clipped_to_zero():
    config = Config(fulfill_mean=-5, fulfill_std=1)
    assert RandomStreams(42).fulfill_time(config) == 0


@pytest.mark.parametrize("bad", [
    {"order_takers": 0},
    {"walk_mean_interarrival": 0},
    {"order_min": 3, "order_max": 1},
    {"warmup_min": 480},
])
def test_invalid_config_is_rejected(bad):
    with pytest.raises(ValueError):
        Config(**bad)
