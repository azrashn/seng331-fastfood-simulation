"""Model parameters of the fast-food simulation (issue #10).

Defaults are the base scenario of docs/PLAN.md. All times are in minutes.
"""

from dataclasses import dataclass


@dataclass(frozen=True)
class Config:
    scenario: str = "ot3_base"

    # servers
    order_takers: int = 3          # shared by both channels (factor: 2, 3, 4)
    walk_staff: int = 2
    drive_staff: int = 2

    # exponential interarrival times (means)
    walk_mean_interarrival: float = 2.5
    drive_mean_interarrival: float = 3.0

    # order time ~ Triangular(min, mode, max)
    order_min: float = 1.0
    order_mode: float = 2.0
    order_max: float = 3.0

    # fulfillment time ~ max(0, Normal(mean, std))
    fulfill_mean: float = 5.0
    fulfill_std: float = 1.5

    # run control
    sim_length_min: float = 480.0
    warmup_min: float = 60.0       # preliminary; Welch pilot decides (#15)
    seed: int = 42

    def __post_init__(self):
        for name in ("order_takers", "walk_staff", "drive_staff"):
            if getattr(self, name) < 1:
                raise ValueError(f"{name} must be at least 1")
        for name in ("walk_mean_interarrival", "drive_mean_interarrival"):
            if getattr(self, name) <= 0:
                raise ValueError(f"{name} must be positive")
        if not (0 <= self.order_min <= self.order_mode <= self.order_max
                and self.order_min < self.order_max):
            raise ValueError("order time needs 0 <= min <= mode <= max, min < max")
        if self.fulfill_std < 0:
            raise ValueError("fulfill_std must not be negative")
        if not 0 <= self.warmup_min < self.sim_length_min:
            raise ValueError("warmup_min must be in [0, sim_length_min)")

    @property
    def total_arrival_rate(self):
        """Customers per minute, both channels together."""
        return 1 / self.walk_mean_interarrival + 1 / self.drive_mean_interarrival

    @property
    def drive_share(self):
        """Fraction of all arrivals that are drive-through."""
        return (1 / self.drive_mean_interarrival) / self.total_arrival_rate
