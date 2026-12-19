# Bongo Kafka for Windows

Build with `./build.ps1` in Windows PowerShell on 64-bit Windows with .NET Framework. Launch `Bongo Kafka.exe`. A second launch brings the existing pet back to the current display.

## Controls

- Click **Game Mode** below Kafka to switch feedback on or off. Drag the six dots to move her.
- W, A, S and D light independently. The glove reaches for the most recently activated key and returns to a held key when you release it.
- Kafka faces you. A left click moves her glove to your right and lights that half gold. A right click lights the half on your left turquoise.
- Click or hold the middle button to depress the pink wheel. Scroll up or down to see the wheel roll and a matching arrow beside it. All three buttons, scrolling and keyboard feedback work together.
- A short white bubble shows common keyboard controls. It shows up to two extra held keys alongside Ctrl, Shift or Alt. Labels use Windows key names and US punctuation symbols.
- Right-click the tray icon to change the size or position, hide extra key names, or exit.

## During gameplay

The pet stays click-through. With Game Mode on, Kafka restores the overlay above covering game windows without activating it. Her position follows resolution changes. If the entire pet disappears in exclusive fullscreen, try a borderless or windowed display mode. If Kafka is visible but idle, check that the switch still says **ON**. Games that prevent Windows from providing input to background applications can still limit feedback.

## Privacy

Game Mode starts off and turns off on session lock and suspend. While enabled, its feedback can be visible over any foreground application, including on a shared screen. Turn it off before typing private information. You can also clear **Show other key names in Game Mode** in the tray menu to limit feedback to WASD and the mouse.

While Game Mode is on, Windows Raw Input supplies keyboard and mouse button changes and vertical scroll direction in the background. Current button states also provide a fallback. The app ignores mouse movement and unlisted controls. Disabling extra labels limits keyboard processing to W, A, S and D. A tap between frames can display briefly. Turning Game Mode off removes both subscriptions and clears input state. No typed text is assembled and no input is logged, saved or uploaded.

## Development checks

Run `./check.ps1` in Windows PowerShell. Add `-Overlay` to test visibility with Kafka running and Game Mode enabled.

The main build includes the app and artwork only. `InputCheck.cs` uses simulated packets and fake polling to test changes in input availability, holds and releases. `StateCheck.cs` tests animation states and artwork bounds. `Timing.cs` presents 420 timed frames offscreen. `Preview.cs` renders a synthetic sequence and takes paths to ffmpeg and an output MP4. Append `--mouse` for a short captioned demo of all three buttons and both scroll directions. These tools use scripted states and do not read the user's keys.

`OverlayCheck.cs` briefly covers the running pet in Game Mode to verify automatic recovery, placement, focus and hit testing. Its `--fullscreen` variant uses a nearly transparent click-through window spanning the monitor.
# License and artwork

The source code and build scripts are available under the MIT License. The character artwork and icon in `assets/` are excluded from that license. Kafka is a character from Honkai: Star Rail and belongs to its respective rights holders. Verify the rights to any artwork before redistribution or commercial use.
