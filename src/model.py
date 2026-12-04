"""SimPy skeleton of the fast-food model (issue #10).

Holds the environment, the three server pools and the random streams.
Customer processes and metric collection come with issue #11.
"""

import simpy

from config import Config
from rng import RandomStreams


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


def run(config=None, seed=None):
    """Build the model and advance the clock to the end of the shift.

    No processes are scheduled yet, so the run only moves the clock.
    """
    restaurant = Restaurant(config or Config(), seed)
    restaurant.env.run(until=restaurant.config.sim_length_min)
    return restaurant
