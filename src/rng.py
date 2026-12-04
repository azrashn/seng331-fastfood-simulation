"""Independent random number streams (issue #10).

Each source of randomness has its own generator, so the number of draws taken
from one stream never shifts the values of another. The four child seeds are
spawned from the run seed; reusing the seed itself four times would give four
identical streams.
"""

import numpy as np

STREAMS = ("walk_arrival", "drive_arrival", "order", "fulfill")


class RandomStreams:
    def __init__(self, seed):
        children = np.random.SeedSequence(seed).spawn(len(STREAMS))
        for name, child in zip(STREAMS, children):
            setattr(self, name, np.random.default_rng(child))

    def walk_interarrival(self, config):
        return self.walk_arrival.exponential(config.walk_mean_interarrival)

    def drive_interarrival(self, config):
        return self.drive_arrival.exponential(config.drive_mean_interarrival)

    def order_time(self, config):
        return self.order.triangular(
            config.order_min, config.order_mode, config.order_max)

    def fulfill_time(self, config):
        return max(0.0, self.fulfill.normal(config.fulfill_mean, config.fulfill_std))
