# Zero-Downtime PR Decomposer — Tutorial Video (60s, 16:9)

A self-contained, animated developer-tutorial video (no talking-head avatar):
dark-mode IDE & terminal, crisp monospace syntax highlighting, smooth
zoom-and-pan push-ins, and a deterministic 60-second timeline.

## Watch it

Open `index.html` in any modern browser (double-click it, or):

```bash
# Windows
start video/index.html
# macOS / Linux
open video/index.html
```

Then press **▶ Play** (or open with `?autoplay=1`). It plays once through
all 5 scenes in exactly 60 seconds.

Controls: `Space` pause/play · `←`/`→` seek ±5s · `1`–`5` jump to a scene ·
`R` restart · click the progress bar to scrub.

## Record it as MP4

The video is a DOM animation, so record it with any screen recorder:

1. Open `index.html` in a browser, press **F11** (fullscreen) and play.
2. Record with **OBS** (recommended), Windows Game Bar, or your OS screen recorder.
3. Export as MP4, 1920×1080, 30–60 fps. The stage is locked to 16:9.

Or generate `demo.mp4` headlessly with [`record.py`](record.py) — it
captures one screenshot per frame by driving `seek()` directly, then
encodes the sequence with ffmpeg:

```bash
python -m pip install playwright
python -m playwright install chromium
winget install Gyan.FFmpeg   # or any ffmpeg on PATH
python video/record.py       # writes video/demo.mp4 (1920×1080, 30 fps, 60s)
```

## Shot list

| Time | Scene | What you see |
|---|---|---|
| 0:00–0:12 | 1 · Install & Trigger | Terminal types `npx skills add kubernetes-zero-downtime-pr-decomposer` → green ✓ badge; split-screen IDE prompt: *“Decompose my breaking user_email column rename into zero-downtime Kubernetes PRs.”* Agent replies with a dry-run plan (no branches/PRs until approved). |
| 0:12–0:26 | 2 · Stacked PRs | GitHub stacked-PRs dependency map, lit bottom-up: **#101** `main ← feat/db-phase-1-expand` (Phase 1: Expand schema & dual-write), **#102** `feat/db-phase-1-expand ← feat/db-phase-2-migrate` (Phase 2: Backfill & switch reads), **#103** `feat/db-phase-2-migrate ← feat/db-phase-3-contract` (Phase 3: Drop legacy column). Rolling-update card: `maxUnavailable: 0`, Pod v1 + Pod v2 side-by-side, no errors. |
| 0:26–0:38 | 3 · EXPAND | `users` inspector: `id`, `email (NOT NULL)`, `primary_email (NULLABLE)`. Alice dual-written (green); Bob still `NULL` — old pods read/write `email` safely. Pod v1 + Pod v2 both active. |
| 0:38–0:50 | 4 · MIGRATE | Backfill job animates to **100% Complete**; `primary_email` becomes `NOT NULL`; Bob backfilled (blue); reads cut over; Pod v1 terminated, only Pod v2 remains. |
| 0:50–1:00 | 5 · CONTRACT | Legacy `email` column fades out; only `id` + `primary_email (NOT NULL)` remain. **0 Dropped Requests / Zero Downtime** metric card, then end card: `npm i kubernetes-zero-downtime-pr-decomposer` on a tech-grid background. |

## Style

- JetBrains Mono / Fira Code typography for all SQL, branch names and CLI.
- Green = additive, blue = backfill/migration, amber/red fade-out = removed legacy.
- Every scene push-ins (Ken Burns zoom/pan) over its full duration.
