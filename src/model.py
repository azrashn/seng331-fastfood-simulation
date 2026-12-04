"""SimPy model of the fast-food restaurant (issues #10 and #11).

Mapping to the event graph (docs/event-graph.md) and to events.csv:

    Arr_W, Arr_D      ARRIVE          Q_order += 1
    StartOrder        ORDER_START     Q_order -= 1, B_order += 1
    EndOrder(k)       ORDER_END       B_order -= 1, Q_k += 1
    StartFulfill(k)   FULFILL_START   Q_k -= 1, B_k += 1
    EndFulfill(k)     FULFILL_END     B_k -= 1

Rows are appended in the order things happen, and an END row is written before
its server is released, so it precedes the START row of the next customer.
"""

import simpy

from config import Config
from metrics import StateTrace, summarize
from rng import RandomStreams

CHANNELS = ("WALK", "DRIVE")


class Restaurant:
    def __init__(self, config, seed=None):
        """`seed` overrides config.seed (one value per replication)."""
        self.config = config
        self.seed = config.seed if seed is None else seed
        self.env = simpy.Environment()
        self.order_takers = simpy.Resource(self.env, capacity=config.order_takers)
        self.walk_staff = simpy.Resource(self.env, capacity=config.walk_staff)
        self.drive_staff = simpy.Resource(self.env, capacity=config.drive_staff)
        self.rng = RandomStreams(self.seed)

        self.customers = []      # one dict per customer, in arrival order
        self.events = []         # rows of events.csv, in the order they happen
        self.state = StateTrace(self.env)
        self._idle = {           # idle server ids of each pool
            "ORDER": set(range(config.order_takers)),
            "WALK": set(range(config.walk_staff)),
            "DRIVE": set(range(config.drive_staff)),
        }

    # ------------------------------------------------------------ processes

    def arrivals(self, channel):
        """Poisson arrivals of one channel, each from its own stream."""
        draw = {"WALK": self.rng.walk_interarrival,
                "DRIVE": self.rng.drive_interarrival}[channel]
        while True:
            yield self.env.timeout(float(draw(self.config)))
            self.env.process(self.customer(channel))

    def customer(self, channel):
        """One visit: order queue, order, channel queue, fulfillment, exit."""
        c = self._new_customer(channel)
        k = channel.lower()
        staff = {"WALK": self.walk_staff, "DRIVE": self.drive_staff}[channel]

        # Arr_W / Arr_D
        self.state.change("L", +1)
        self.state.change("Q_order", +1)
        self._log(c, "ARRIVE", -1)
        order_request = self.order_takers.request()
        yield order_request

        # StartOrder
        server = self._seize("ORDER")
        c["order_start"], c["order_server"] = self._now(), server
        self.state.change("Q_order", -1)
        self.state.change("B_order", +1)
        self._log(c, "ORDER_START", server)
        yield self.env.timeout(c["order_time"])

        # EndOrder(k): record first, then free the order taker
        c["order_end"] = self._now()
        self.state.change("B_order", -1)
        self.state.change(f"Q_{k}", +1)
        self._log(c, "ORDER_END", server)
        self._idle["ORDER"].add(server)
        self.order_takers.release(order_request)
        fulfill_request = staff.request()
        yield fulfill_request

        # StartFulfill(k)
        server = self._seize(channel)
        c["fulfill_start"], c["fulfill_server"] = self._now(), server
        self.state.change(f"Q_{k}", -1)
        self.state.change(f"B_{k}", +1)
        self._log(c, "FULFILL_START", server)
        yield self.env.timeout(c["fulfill_time"])

        # EndFulfill(k): record first, then free the worker
        c["fulfill_end"] = self._now()
        self.state.change(f"B_{k}", -1)
        self.state.change("L", -1)
        self._log(c, "FULFILL_END", server)
        self._idle[channel].add(server)
        staff.release(fulfill_request)

    # ------------------------------------------------------------ helpers

    def _now(self):
        return float(self.env.now)

    def _new_customer(self, channel):
        # Both service times are drawn on arrival, so a customer keeps them in
        # every scenario with the same arrivals (common random numbers).
        c = {
            "customer_id": len(self.customers) + 1,
            "channel": channel,
            "arrival": self._now(),
            "order_time": float(self.rng.order_time(self.config)),
            "fulfill_time": float(self.rng.fulfill_time(self.config)),
            "order_start": None, "order_end": None, "order_server": None,
            "fulfill_start": None, "fulfill_end": None, "fulfill_server": None,
        }
        self.customers.append(c)
        return c

    def _seize(self, pool):
        """Lowest-numbered idle server (docs/assumptions.md, section 6)."""
        server = min(self._idle[pool])
        self._idle[pool].remove(server)
        return server

    def _log(self, c, event, server_id):
        self.events.append({
            "time": self._now(), "customer_id": c["customer_id"],
            "channel": c["channel"], "event": event, "server_id": server_id,
        })

    # ------------------------------------------------------------ run

    def simulate(self):
        """Run one shift and return its results (see `run`)."""
        for channel in CHANNELS:
            self.env.process(self.arrivals(channel))
        self.env.run(until=self.config.sim_length_min)
        return {
            "scenario": self.config.scenario,
            "seed": self.seed,
            "metrics": summarize(self.config, self.customers, self.state.history),
            "customers": self.customers,
            "state": self.state.history,
            "events": self.events,
        }


def run(config=None, seed=None):
    """One replication of the model.

    Returns a dict:
        scenario, seed
        metrics     output measures, warm-up excluded (see metrics.summarize)
        customers   one dict per customer; times not reached are None
        state       {variable: [(time, value), ...]}, from t = 0
        events      rows of events.csv as dicts, from t = 0
    """
    return Restaurant(config or Config(), seed).simulate()
