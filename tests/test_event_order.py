"""Same-time row order of events.csv (docs/event-log-format.md).

Rows with equal time are written in the order they happen, so an END row is
logged before its server is released and therefore precedes the START row of
the next customer on that server. These tests pin that the validator accepts
this order and rejects the reverse. The simulation's own output has to pass
the same validator once issue #11 logs events.
"""

import shutil
from pathlib import Path

import pytest

from validate_event_log import HEADER, validate

MOCK = Path(__file__).resolve().parent.parent / "unity/Assets/StreamingAssets/mock"

# order taker 0 finishes customer 1 and takes customer 2 at t = 3
ORDER_HANDOVER = (
    ["1.0,1,WALK,ARRIVE,-1",
     "1.0,1,WALK,ORDER_START,0",
     "2.0,2,WALK,ARRIVE,-1"],
    "3.0,1,WALK,ORDER_END,0",
    "3.0,2,WALK,ORDER_START,0",
)

# walk-in worker 0 finishes customer 1 and takes customer 2 at t = 8
FULFILL_HANDOVER = (
    ["1.0,1,WALK,ARRIVE,-1",
     "1.0,1,WALK,ORDER_START,0",
     "2.0,2,WALK,ARRIVE,-1",
     "2.0,2,WALK,ORDER_START,1",
     "3.0,1,WALK,ORDER_END,0",
     "3.0,1,WALK,FULFILL_START,0",
     "4.0,2,WALK,ORDER_END,1"],
    "8.0,1,WALK,FULFILL_END,0",
    "8.0,2,WALK,FULFILL_START,0",
)

HANDOVERS = pytest.mark.parametrize(
    "before, end, start", [ORDER_HANDOVER, FULFILL_HANDOVER],
    ids=["order", "fulfill"])


def check(folder, rows):
    shutil.copy(MOCK / "meta.json", folder / "meta.json")
    text = "\n".join([",".join(HEADER), *rows]) + "\n"
    (folder / "events.csv").write_text(text, encoding="utf-8")
    return validate(folder)


@HANDOVERS
def test_end_before_next_start_is_valid(tmp_path, before, end, start):
    assert check(tmp_path, [*before, end, start]) == []


@HANDOVERS
def test_start_before_end_at_same_time_is_rejected(tmp_path, before, end, start):
    errors = check(tmp_path, [*before, start, end])
    assert any("already serving customer 1" in e for e in errors)
