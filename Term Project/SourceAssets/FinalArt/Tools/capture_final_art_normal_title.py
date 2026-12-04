"""Capture the normal Windows title screen without opening or changing a save."""
import ctypes
import hashlib
import os
from pathlib import Path
import subprocess
import time

from PIL import ImageGrab
import win32con
import win32gui
import win32process

root = Path.cwd()
qa = root / "Docs/FinalArt/QA/Checkpoint_Windows"
exe = root / "Builds/FinalArtCheckpoint/Windows/ElectricWorld_LastLight.exe"
saves = (Path(os.environ["USERPROFILE"]) / "AppData/LocalLow/DefaultCompany"
         / "ELECTRIC WORLD - LAST LIGHT (Demo)")


def snapshot():
    return {f.name: hashlib.sha256(f.read_bytes()).hexdigest() for f in saves.glob("ew_lastlight_save*")}


def find_window(pid):
    found = []

    def collect(hwnd, _):
        if win32gui.IsWindowVisible(hwnd) and win32process.GetWindowThreadProcessId(hwnd)[1] == pid:
            found.append(hwnd)
        return True

    win32gui.EnumWindows(collect, None)
    return found[0] if found else None


ctypes.windll.user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
before = snapshot()
proc = subprocess.Popen([str(exe), "-screen-width", "1280", "-screen-height", "720",
                         "-screen-fullscreen", "0", "-logFile", str(qa / "Normal_Title_Player.log")])
try:
    hwnd = None
    for _ in range(100):
        hwnd = find_window(proc.pid)
        if hwnd:
            break
        if proc.poll() is not None:
            raise RuntimeError("Player exited before creating a window")
        time.sleep(0.15)
    if hwnd is None:
        raise RuntimeError("Player window was not visible")
    win32gui.SetWindowPos(hwnd, win32con.HWND_TOPMOST, 5, 5, 1040, 640, win32con.SWP_SHOWWINDOW)
    time.sleep(9)
    left, top, right, bottom = win32gui.GetClientRect(hwnd)
    start = win32gui.ClientToScreen(hwnd, (left, top))
    end = win32gui.ClientToScreen(hwnd, (right, bottom))
    screenshot = ImageGrab.grab(bbox=(*start, *end), all_screens=True).convert("RGB")
    luminance = screenshot.convert("L")
    if len(luminance.getcolors(maxcolors=256)) < 20:
        raise RuntimeError("Title screenshot has insufficient visible detail")
    screenshot.save(qa / "Normal_Title.png")
    win32gui.PostMessage(hwnd, win32con.WM_CLOSE, 0, 0)
    proc.wait(timeout=8)
finally:
    if proc.poll() is None:
        proc.terminate()
        proc.wait(timeout=8)
assert snapshot() == before, "The normal title run changed a save"
print("Normal title capture saved; existing save hashes match")
