#!/usr/bin/env python3
"""Render video/index.html to a real MP4 (video/demo.mp4).

The tutorial is a DOM animation driven by `seek(t)` / `render()`, so it
can be captured deterministically: for each frame, set the timeline
position with `seek()` and take a screenshot, then encode the PNG
sequence with ffmpeg. No OBS / screen recording needed.

Prerequisites:
    python -m pip install playwright
    python -m playwright install chromium
    ffmpeg on PATH (e.g. `winget install Gyan.FFmpeg`)

Usage:
    python video/record.py [--output video/demo.mp4] [--fps 30]
                           [--width 1920] [--height 1080] [--keep-frames]
"""

import argparse
import functools
import http.server
import shutil
import subprocess
import sys
import threading
from pathlib import Path

from playwright.sync_api import sync_playwright


def find_ffmpeg() -> str | None:
    if found := shutil.which("ffmpeg"):
        return found
    # winget installs Gyan.FFmpeg outside PATH until the shell restarts.
    for base in [
        Path.home() / "AppData/Local/Microsoft/WinGet/Packages",
        Path.home() / "AppData/Local/Microsoft/WinGet/Packages/Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe",
    ]:
        hits = list(base.glob("**/ffmpeg.exe"))
        if hits:
            return str(hits[0])
    return None


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", default="video/demo.mp4")
    parser.add_argument("--fps", type=int, default=30)
    parser.add_argument("--width", type=int, default=1920)
    parser.add_argument("--height", type=int, default=1080)
    parser.add_argument("--duration", type=float, default=60.0)
    parser.add_argument("--keep-frames", action="store_true")
    args = parser.parse_args()

    root = Path(__file__).resolve().parent
    output = Path(args.output).resolve()
    frames_dir = root / ".frames"
    if frames_dir.exists():
        shutil.rmtree(frames_dir)
    frames_dir.mkdir()

    # Serve index.html over HTTP (file:// can block JS in some configs).
    handler = functools.partial(http.server.SimpleHTTPRequestHandler, directory=str(root))
    server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    url = f"http://127.0.0.1:{server.server_port}/index.html"
    print(f"Serving {root} at {url}")

    total = int(args.duration * args.fps)
    with sync_playwright() as pw:
        browser = pw.chromium.launch()
        page = browser.new_page(viewport={"width": args.width, "height": args.height})
        page.goto(url, wait_until="networkidle")
        # Hide the start overlay: it would otherwise sit in front of the
        # animation for every frame (animation behind, play button front).
        page.evaluate("document.getElementById('overlay').classList.add('hidden')")
        # The page exposes seek() as a global function; drive it directly
        # instead of relying on wall-clock requestAnimationFrame timing.
        for i in range(total):
            page.evaluate(f"seek({i / args.fps})")
            page.screenshot(path=str(frames_dir / f"{i:04d}.png"))
            if i % 200 == 0:
                print(f"  frame {i}/{total}")
        browser.close()
    server.shutdown()
    print(f"Captured {total} frames at {args.fps} fps")

    ffmpeg = find_ffmpeg()
    if not ffmpeg:
        print("ffmpeg not found; frames kept in .frames/. Install ffmpeg and encode manually.")
        return 1
    output.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        [
            ffmpeg, "-y",
            "-framerate", str(args.fps),
            "-i", str(frames_dir / "%04d.png"),
            "-c:v", "libx264", "-pix_fmt", "yuv420p",
            "-crf", "18", "-preset", "medium",
            "-movflags", "+faststart",
            str(output),
        ],
        check=True,
    )
    if not args.keep_frames:
        shutil.rmtree(frames_dir)
    print(f"Wrote {output} ({output.stat().st_size / 1e6:.1f} MB)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
