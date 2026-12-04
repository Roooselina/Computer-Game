"""Compare process memory during the same built-in Windows smoke sequence."""
import csv
import os
from pathlib import Path
import re
import subprocess
import time

import psutil

ROOT = Path.cwd()
QA = ROOT / "Docs/FinalArt/QA"
SMOKE = Path(os.environ["TEMP"]) / "ew_smoke" / "smoke.txt"


def sample(build, label):
    exe = ROOT / f"Builds/{build}/Windows/ElectricWorld_LastLight.exe"
    proc = psutil.Popen([str(exe), "-ewSmoke", "-screen-width", "1280", "-screen-height", "720",
                         "-screen-fullscreen", "0", "-logFile", str(QA / f"Perf_{label}_Player.log")])
    start = time.monotonic()
    rows = []
    clock = time.time() - 1
    phase = "boot"
    while proc.poll() is None and time.monotonic() - start < 130:
        try:
            if SMOKE.stat().st_mtime >= clock:
                current = SMOKE.read_text(encoding="utf-8").splitlines()[-1]
                match = re.search(r"\b(ch\d+_\w+)\b", current)
                if match:
                    phase = match[1]
                elif "P01" in current:
                    phase = "P01"
                elif "타이틀: True" in current:
                    phase = "title"
            mem = proc.memory_info()
            cpu = proc.cpu_times()
            rows.append((label, phase, round(time.monotonic() - start, 3), mem.rss, mem.private,
                         round(cpu.user + cpu.system, 3)))
        except (OSError, IndexError, psutil.NoSuchProcess):
            pass
        time.sleep(0.25)
    if proc.poll() is None:
        proc.terminate()
        proc.wait(timeout=10)
    (QA / f"Perf_{label}_Smoke.txt").write_text(SMOKE.read_text(encoding="utf-8"), encoding="utf-8")
    if proc.returncode:
        raise RuntimeError(f"{label} smoke exit code {proc.returncode}")
    return rows


def main():
    rows = sample("FinalArt", "baseline") + sample("FinalArtCheckpoint", "checkpoint")
    with (QA / "Checkpoint_Process_Samples.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["build", "phase", "elapsed_s", "working_set_bytes", "private_bytes", "process_cpu_s"])
        writer.writerows(rows)


if __name__ == "__main__":
    main()
