import ctypes
from ctypes import wintypes
import sys
import time
from pathlib import Path
from PIL import ImageGrab

pid = int(sys.argv[1])
output = Path('Docs/FinalPolish/QA/UnityEnvironment_2026-12-01')
u = ctypes.windll.user32
u.SetProcessDPIAware()
wins = []
@ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
def pick(hwnd, _):
    proc = wintypes.DWORD()
    u.GetWindowThreadProcessId(hwnd, ctypes.byref(proc))
    if proc.value == pid and u.IsWindowVisible(hwnd):
        title = ctypes.create_unicode_buffer(512)
        u.GetWindowTextW(hwnd, title, len(title))
        wins.append((hwnd, title.value))
    return True

u.EnumWindows(pick, 0)
hwnd, title = next((w for w in wins if 'Title' in w[1] and 'Unity' in w[1]), (0, ''))
if not hwnd:
    raise RuntimeError(f'Title editor window unavailable: {wins}')
u.ShowWindow(hwnd, 9)
u.SetForegroundWindow(hwnd)
time.sleep(0.8)
if u.GetForegroundWindow() != hwnd:
    raise RuntimeError('Unity window could not be focused')
rect = wintypes.RECT()
u.GetWindowRect(hwnd, ctypes.byref(rect))
bounds = (rect.left, rect.top, rect.right, rect.bottom)

def capture(name):
    ImageGrab.grab(bbox=bounds, all_screens=True).save(output / name)

def toggle():
    if u.GetForegroundWindow() != hwnd:
        raise RuntimeError('Unity window lost focus')
    for key, flags in ((0x11, 0), (0x50, 0), (0x50, 2), (0x11, 2)):
        u.keybd_event(key, 0, flags, 0)

def click(x, y):
    if u.GetForegroundWindow() != hwnd:
        raise RuntimeError('Unity window lost focus')
    u.SetCursorPos(rect.left + x, rect.top + y)
    time.sleep(0.12)
    u.mouse_event(2, 0, 0, 0, 0)
    time.sleep(0.08)
    u.mouse_event(4, 0, 0, 0, 0)

before = ImageGrab.grab(bbox=bounds, all_screens=True)
if before.size != (1296, 1388) or before.getpixel((591, 79))[:3] != (74, 74, 74):
    # Use the previously captured toolbar to ensure the view is in edit mode.
    from PIL import Image, ImageChops
    previous = Image.open(output / 'editor-edit-mode.png')
    region = (588, 73, 627, 97)
    if before.size != previous.size or ImageChops.difference(before.crop(region), previous.crop(region)).getbbox():
        raise RuntimeError('Unexpected toolbar layout or play state')
click(606, 85)
time.sleep(4)
click(403, 861)
time.sleep(2)
capture('editor-after-quit.png')
from PIL import Image, ImageChops
previous = Image.open(output / 'editor-edit-mode.png')
after = Image.open(output / 'editor-after-quit.png')
region = (590, 74, 625, 97)
if ImageChops.difference(after.crop(region), previous.crop(region)).getbbox():
    raise RuntimeError('Title Quit did not restore the edit-mode toolbar')
print('Play button and title Quit confirmed')
