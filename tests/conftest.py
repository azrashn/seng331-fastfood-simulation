import sys
from pathlib import Path

# the modules in src/ are imported flat (as the notebook will do)
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "src"))
