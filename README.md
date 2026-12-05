# cs2 gpt auto clipper media

Windows source project for CS2 RoundClip. Repository slug: `cs2-gpt-auto-clipper-media`.

A Windows notification-area app that saves full CS2 rounds when your own kills meet a 1K–5K minimum. Default destination: the current Windows user's **Videos** known folder, inside `cs2 media`. RoundClip creates `1k` through `7k` subfolders there automatically; larger kill counts get a matching folder when saved.

## Run

Build the app with the command below, then open `dist\CS2 RoundClip.exe`. It detects CS2 and installs/repairs its own `gamestate_integration_roundclip.cfg` automatically. No Connect button is needed. It checks configuration every 30 seconds and resets capture and round tracking for each new CS2 process, including quick relaunches. If CS2 was already running when the configuration was first added, one game restart may still be needed; no supported hot-reload method has been verified. After setup, opening and closing CS2 reconnects automatically. Use **Fullscreen Windowed** for Windows Graphics Capture. The app starts recording at freeze time; launching it halfway through a round waits for the next full round.

The app starts in the taskbar's hidden-icons area. Click or right-click the RoundClip tray icon to open its controls: minimum kills (1K–5K), auto clipping on/off, Windows startup, save folder, diagnostics, and Quit. More settings opens the optional full window. Windows decides whether its icon sits in the overflow area or is pinned.

Select **Start with Windows** to launch silently in the tray at your next Windows sign-in. This option starts disabled. The app uses your own account's Run registry key, with no administrator access or scheduled service.

## Recording behavior

- 1920 × 1080, 60 FPS, H.264 using NVIDIA NVENC. An RTX 3050 is not required; any NVIDIA GPU with a compatible NVENC encoder and current driver may work. AMD and Intel GPUs are not supported by this encoder setup. CQP 22, P1 preset, one pass, no lookahead or adaptive quantization. There is no CPU video-encoder fallback.
- Windows Graphics Capture targets `cs2.exe` only. It never adds a display/desktop capture source and does not inject a capture hook into CS2.
- Audio uses a separate application-loopback source constrained to `cs2.exe`; it creates no microphone or desktop audio sources. CS2's own sounds, including voice chat played by CS2, are part of that process's audio. If you enable microphone monitoring inside the game, those monitored sounds are already in CS2's output.
- Records freeze time through round end with a three-second tail. On servers that skip the freeze-time phase, capture starts between rounds after a known round end, preserving the start of the next live round. Joining mid-round still waits for a known boundary before calling a recording complete.
- Only your Steam ID's kills count. Spectating another player cannot qualify a round. Warmup and deathmatch without round boundaries are excluded.
- Rounds are encoded to `.roundclip-temp` in the selected save folder. Below-threshold files are deleted; qualifying files move into the main folder. There is no second encoding pass. Temporary disk writes are necessary to preserve the beginning of a round before its final kill count is known.
- A notification such as **Clipped full 2K** is sent only after the file has closed and moved successfully. Click the notification to reveal it. Windows Do Not Disturb or disabled notifications can suppress the banner.
- Qualifying recordings interrupted by a disconnect, disabling capture, or quitting go into `Recovered` and are explicitly labeled interrupted. Files left by a crash remain in `.roundclip-temp` for recovery. Existing clips are never pruned automatically.
- Final clips use MP4 with H.264 video, AAC audio, and fast-start metadata for sharing. Temporary capture uses crash-recoverable MKV; qualifying recordings are remuxed into MP4 without re-encoding. The temporary MKV is removed only after the MP4 is saved successfully. Aspect ratio is preserved with black bars where necessary. A 1080p output cannot recover detail if you play at a lower resolution.

All recording uses GPU, encoder, audio, and disk resources. Zero frame-time/FPS impact and perfectly steady 60 FPS under GPU saturation cannot be guaranteed. Close other recorders such as Medal to avoid duplicate encoder load. Actual CS2 gameplay and audio isolation should be verified with a real round on this PC.

If data never connects after first-time setup while CS2 was already open, restart the game once. Setup and reconnection retry automatically. If video never becomes ready, use Fullscreen Windowed and leave CS2 unminimized. Settings and diagnostics are in `%LOCALAPPDATA%\CS2 RoundClip`.

## Build

Requires Windows PowerShell, Windows 10/11, .NET Framework 4.8, an NVIDIA GPU with a current driver, the Microsoft Visual C++ x64 runtime, and FFmpeg for MP4 export. The build script can copy FFmpeg from PATH or from an explicit path.

```powershell
.\build.ps1 -DownloadRuntime -FFmpegPath "C:\path\to\ffmpeg.exe"
```

To use an `ffmpeg.exe` already on PATH, omit `-FFmpegPath`. To run the optional source tests, add `-Test`.

The capture runtime is pinned to OBS Studio 33.0.2. Its ZIP SHA-256 is checked before extraction. The full OBS interface is never launched; the application calls libobs directly and loads only capture, audio, muxing, and NVENC modules. Keep `runtime`, `obs-nvenc-test.exe`, and `obs-ffmpeg-mux.exe` beside the app.

`tests\RoundTrackerTests.cs` exercises round boundaries, own-player kills, late updates, disconnects, stale payloads, and real loopback HTTP authentication. The optional `--probe` command records a synthetic color source with NVENC; it does not capture the desktop or open CS2.

## Third-party source and licensing

RoundClip source is provided under GPL-2.0-or-later. OBS Studio and its bundled libraries retain their original notices and licenses. OBS source for the pinned runtime: https://github.com/obsproject/obs-studio/tree/33.0.2 . Capture implementation: https://github.com/obsproject/obs-studio/blob/33.0.2/plugins/win-capture/window-capture.c . Process-audio implementation: https://github.com/obsproject/obs-studio/blob/33.0.2/plugins/win-wasapi/win-wasapi.cpp .



Connection alerts: after 30 seconds without CS2 game data or usable video, RoundClip sends a warning with recovery steps. A previously connected feed going silent for 12 seconds also warns while CS2 remains open. Setup, encoder, recording, and save failures warn too. Repeated alerts for an ongoing issue are suppressed, with a two-minute cooldown across recurrences. Closing CS2 normally or pausing auto clipping does not trigger missing-data/video warnings. Windows Do Not Disturb can suppress notification banners.

Saved full clips are named by kill count: `1k.mp4`, `2k.mp4`, `4k.mp4`. Repeated counts use `4k (2).mp4`, etc., and never overwrite an existing file. Interrupted recordings stay labeled in Recovered. Notifications use Windows notification banners only. Use Test notification from the tray menu. Windows notification settings and Do Not Disturb can suppress banners. Requests and Windows display callbacks are logged.

The MP4 exporter requires bundled `ffmpeg.exe` beside the app. Stream copy preserves the original H.264/AAC quality and 60 FPS. Discord upload limits still apply to file size. Original existing MKVs are archived in Original MKV after MP4 conversion. FFmpeg source and license information: https://ffmpeg.org/legal.html .

Kill verification: if the feed has switched away from your player at round end, the recording is held while your own cumulative kill total is checked at respawn. Current-round kills are excluded from that reconciliation. If the final count cannot be verified within 30 seconds, the MP4 is preserved in Recovered/Unverified rather than deleted. These review clips may be below the configured minimum. Notifications can consequently arrive after respawn.

Clips automatically sort into kill-count folders under your save folder: 1k through 7k are created up front. For example, a 2-kill clip saves as 2k/2k.mp4. Repeated filenames are numbered inside each folder. Larger kill counts create their own matching folder. Interrupted known-count clips sort within Recovered; unverified counts remain in Recovered/Unverified.
