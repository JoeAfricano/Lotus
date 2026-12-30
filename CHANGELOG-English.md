# Version history (English)

Release notes in English, shown on the What's new page when Lotus is in English. The full history (in Portuguese) is in [CHANGELOG.md](CHANGELOG.md).

## 2.1.13-beta "Lotus 2.0.13 Beta" (30/12/2026)

### Fixed
- **The screen rate did not change in games that take a while to start.** With frame generation or RivaTuner's Reflex limiter, Lotus waits for RivaTuner to recognize the game before changing the screen rate. It waited only 5 seconds, and games like The Witcher 3 take longer between the launcher, the intro videos and preparing the graphics. Lotus now waits up to 90 seconds, checking less often after the first seconds.
## 2.1.12-beta "Lotus 2.0.12 Beta" (30/12/2026)

### New
- **Frame generation switch in the play modes.** The **Modo PC** and **Modo Console** cards now have a **Frame generation** switch. On, Lotus sets the game up for NVIDIA frame generation on a screen without G-Sync/FreeSync: the driver's V-Sync for that game only and RivaTuner's Reflex limiter at the mode's rate. Off, it goes back to the mode's normal setup. On the card in use, Lotus asks first and applies it right away; nothing changes without your OK.

### Good to know
- Turn frame generation on in the game's own menu too. Lotus does not touch the game's graphics options.
- In the Xbox version of Hogwarts Legacy, in Modo Console (60 Hz), frame generation made the heavy parts of the castle much steadier (from 110–131 to 10–34 frames over 25 ms in 28 s of walking), for a slightly higher but steadier delay. Measured on this PC (RTX 5060), with the game back in the courtyard between tests.
## 2.1.11-beta "Lotus 2.0.11 Beta" (29/12/2026)

### Fixed
- **Modo Console in Xbox / Game Pass games.** In games installed from the Xbox app (such as Hogwarts Legacy), Modo Console did not switch the screen's Hz: Windows shows these games in a hidden folder, so Lotus did not recognize them. Now the screen goes to the chosen Hz (for example, 60 Hz) as soon as the game is in front, and back to normal when you close it. With the right Hz, the small stutters from a 75 Hz screen with the game capped at 60 FPS are gone.

### Good to know
- Checked on the Xbox version of Hogwarts Legacy: the screen went to 60 Hz and stayed there, and a second pass through the same area ran at 60 FPS with no stutter. A short hitch the first time the game loads a new place comes from the game itself.
## 2.1.9-beta "Lotus 2.0.9 Beta" (22/12/2026)

### New
- **Home with your game's pictures.** The top of Home now runs edge to edge, with your last game's art and the same pictures the Game list shows, changing every 10 seconds. The page and the Play button take the game's color. Pictures load at your window's size, one at a time, and stop changing when Lotus is not in front. If a game has no large pictures, its cover is shown sharp, at its own size.
- **The essentials at a glance.** Right below are PC readiness, with a big number, and three short answers: your saves, the PC profile and your diary. One click takes you to the right screen.
- **Themes in one gallery.** Modes, ready-made themes and "My themes" are together, with the theme in use marked and filters for dark, light and yours. The button color now works on any theme, and you can go back to the previous theme.
- **Making a theme is simple.** The **Simple** tab has three steps: light or dark, one color and the background. The **Advanced** tab is still there, split into colors, cards and animated background, with ready colors to pick and a button that matches the colors for you.
- **Living covers.** Point at a cover and it gets an edge of light and shows the hours played.

### Improved
- **Smoother navigation.** The menu answers at once, even when you go quickly through several screens. Scrolling the Game list and Settings is much lighter, and Discover in Lotus Mode opens faster.
- **Less memory over time.** The Game list only builds the covers near the screen, and screens no longer rebuild what has not changed.
- **Back to the same place.** Open a game in the Game list, go back, and the list is where you left it.
- **The live chart keeps the last minute** when you leave the screen and come back.
- **Colors that mean something in Tools.** Green means all is well, and progress messages stay neutral.
- **Uninstalling Lotus leaves the PC tidy.** Before it goes, it undoes anything still pending, such as an unfinished Game profile or a kept game. If you want, it also puts back the DNS, RivaTuner and NVIDIA settings it applied.

### Fixed
- **Your data is better protected.** If a preferences, favorites or notes file gets damaged, Lotus uses the last good copy and sets the damaged file aside instead of writing over it.
- **Program leftovers with saves.** When you uninstall a program, folders that may hold your saves or settings are shown but never ticked for you.
- **DNS for each connection.** Cable and Wi-Fi each keep their own original DNS, and undo puts both back.
- **Game profile that did not undo everything.** If a step fails on the way back, Lotus keeps the original value and tries again later.
- **Updates at the wrong time.** An update no longer starts with a game open or kept, or with Lotus Mode on screen.
- **Lotus backup with a file in use.** The backup goes on and tells you what stayed out.
- **Your theme is no longer replaced by another with the same name**, and a theme of yours is not lost when you pick another.
- **Messages that vanished.** When two question windows came up together, the second was lost. Now it waits its turn.
- **Language.** Changing the language now also changes the results shown in Tools.

## 2.1.8-beta "Lotus 2.0.8 Beta" (20/12/2026)

### New
- **Screen Hz on the Neon overlay.** At the top right of the FPS number, the Lotus Neon overlay shows in small type how many Hz the screen is running right now (for example, "75 Hz"). The number comes from RivaTuner itself and changes in real time, so you can see at once whether the FPS and the screen match: a 75 FPS limit on a 60 Hz monitor, for example, becomes visible. The value is rounded up (74.97 Hz shows as 75). If RivaTuner cannot read the screen, the text is hidden; a made-up number is never shown.
- Your Neon overlay gets the Hz by itself when Lotus opens, as long as you have not changed the layout by hand. RivaTuner shows it from the next time it opens.

## 2.1.7-beta "Lotus 2.0.7 Beta" (18/12/2026)

### New
- **Play on the TV (experimental).** Lotus Mode has a new **On the TV** tab. The PC runs the game and sends the picture over your home network to your Android TV, and you play with the controller connected to the TV. Lotus installs and sets up Sunshine on the PC (from its official GitHub, SHA-256 checked, after you confirm), and the TV uses Moonlight, free on the Play Store. You type the TV's PIN with the controller.
- **Recommended settings, ready.** The tab shows, as a table, what to set in Moonlight on the TV: 1440p, 60 FPS, the right bitrate for your network, "Prefer lowest latency" pacing and the H.264 codec, which on many TVs shows the picture sooner than HEVC.
- **TV mode while streaming.** Lotus notices when the TV starts playing, from any Moonlight app. The PC screen stays at the TV's 60 Hz without changing its resolution, and the PC monitor dims while the game runs. If a launcher or an error window covers Lotus with no game open, Lotus comes back to the front by itself, since on the TV you only have the controller.
- **Lotus cover in Moonlight.** The Lotus app shows the Lotus icon on the TV.

### Improved
- **Sharper Lotus Mode opening.** The flower and title of the opening are larger, with crisper outlines.

### Fixed
- **Black screen when Lotus Mode opened straight from the TV.** The opening now waits for the window to be ready.

## 2.1.6-beta "Lotus 2.0.6 Beta" (13/12/2026)

### Improved
- **Instant screens.** Each menu section is kept after your first visit, so going back to it is immediate. Its data still refreshes on every visit.
- **Even less memory over time.** The glow on Home's readiness ring took a little more memory on every visit. That is fixed, and Lotus stays steady even after a long time open.
- **Sharper Home art.** The game art at the top of Home now loads at a higher resolution.
- **Lighter update check.** Lotus keeps GitHub's last answer and downloads the list again only when something changed. This avoids the "couldn't check" notice when the app is opened many times in a row.

## 2.1.5-beta "Lotus 2.0.5 Beta" (13/12/2026)

### Improved
- **Switching screens is light again.** Every screen you visited stayed in memory after you left it. Over time Lotus kept taking more RAM and could freeze for up to 1.5 seconds when switching screens. Screens you leave are now released: Lotus uses much less memory after long use, and switching stays quick.

### Fixed
- **Game art spilling out on Home.** With Windows animations on, the game art at the top of Home grew past its card and showed as a bigger frame around it. It now stays inside the card.

## 2.1.4-beta "Lotus 2.0.4 Beta" (12/12/2026)

### Fixed
- **The controller moved Lotus Mode while a game was open.** Some games open on top of Lotus Mode without Windows handing the focus to them, so the controller drove both at once. Lotus now obeys the controller and keyboard only while it is visible in front and, if the game is on top, hands the focus to it.
- **Button held when coming back from the game.** A button you are still holding when you return to Lotus Mode no longer counts as a press.

## 2.1.3-beta "Lotus 2.0.3 Beta" (12/12/2026)

### Improved
- **The good save copy is no longer deleted.** If a game's save shrinks to less than half, for example because it was lost or you started over, Lotus keeps the last complete copy even if you keep playing. Before, newer copies could push it out. It also keeps the last copy from up to two earlier weeks and warns you when a save shrinks after a session.
- **Newer saves when restoring.** Lotus shows the saves created after the backup and can take them out of the folder, so the game does not open one of them instead of the restored one. They are kept in the "Before restoring" copy. If any may belong to another world or character, the option starts unselected.
- **Games you added are recognized by their files.** If the game folder moves, add the game again and Lotus recognizes it, keeping its saves and journal linked.
- **More complete Lotus backup.** The `.lotusbackup` file now also carries the list of games you added and, if a save shrank, the last complete copy along with the newest one.

### Fixed
- **Save restored, but the game showed "New game".** Some games keep saves in a folder named after the Steam user number. If that number changed since the backup, Lotus tells you and offers to put the save in the folder the game uses now. Some games may refuse a save from another user.

## 2.1.2-beta "Lotus 2.0.2 Beta" (12/09/2026)

### Improved
- **The same Lotus flower everywhere, with a 3D finish.** The Lotus opening now shows the same flower as the icon, opening petal by petal. Before, it showed a different flower. The side menu, the Lotus Mode bar and opening, the program icon, the installer and the GitHub page all use the same design in higher quality: petals with volume and soft shadows, a polished rose-gold edge and a shining center.
- **Sharper icon.** The program icon was redrawn in 10 sizes, so it also looks clean on the taskbar and in the tray.

## 2.1.1-beta "Lotus 2.0.1 Beta" (12/09/2026)

### Improved
- **Lotus Mode with the mouse.** Hovering now only lights the item, without the screen sliding, so clicks land the first time. The background and game name change when the cursor rests for a moment. The wheel scrolls rows sideways, the mouse back button goes back and the hints at the bottom can be clicked. If you pick up the controller, it continues from where the mouse was.
- **Highlights no longer cut off.** The focus outline of Discover filters and of the Home, Library and Diary rows is no longer clipped.
- **Lighter Discover.** Covers use less memory.

### Fixed
- **Background of some games in Lotus Mode.** Games without large art, such as GTA V Enhanced, no longer keep the previous game's background.
- **"Undo profile" only undoes the latest change.** It could go back to an old change, for example switching the power plan to Balanced. Now it only undoes the latest applied change, shows its date and, if that change didn't alter anything, says there is nothing to undo.

## 2.1.0-beta "Lotus 2.0 Beta" (12/08/2026)

> **Lotus Mode is in development.** It is new and may have bugs. If something odd happens, leave Lotus Mode with B and tell us in [Report a problem](../../issues/new/choose).

### New
- **Lotus Mode: Lotus the console way, for playing with a controller.** Open it with the "Lotus Mode" button in the title bar. It has an animated opening, a universe background and full controller navigation (LB/RB switch tabs, A opens, B goes back).
  - **Home:** your current game up front, with the background cycling through the game's own pictures, your games, and the Timeline with the games you played last.
  - **Library:** all your games, filtered by store.
  - **Discover:** the Game list on the controller. Browse top sellers, trending, new releases and more, search with the on-screen keyboard and mark "Want to play" to download later.
  - **Diary:** your My diary to read from the couch: notes, ratings, achievements and sessions for each game. Editing stays in regular Lotus.
  - **Game page:** game pictures, a diary card and a one-button choice between **PC Mode** and **Console Mode**.
- **Keep game (in development).** While playing, hold the two middle buttons of the controller and choose "Keep game": the game freezes, leaves the screen and the memory it used is free for the rest of the PC. With "Continue" it comes back to the same scene, fading in from black with the sound rising gently.
  - **Shut down and keep:** the PC hibernates and, when it starts again, Lotus Mode opens on the game ready to continue.
  - Before closing a kept game, or shutting down without hibernating, Lotus warns that the game will come back from its last save, not the exact scene.
  - "Keep game" can be turned off in Lotus Mode options. Online games and games with anti-cheat are never kept.
- **The screen stays in the mode you chose.** Opening Lotus Mode doesn't change the refresh rate. It only changes in Console Mode and goes back to normal when the game really closes.

### Fixed
- Lotus notices when a game closes even if the program that launched it stays open, and puts the screen and profile back to normal.

## 2.0.15-beta "Lotus 1.0.15 Beta" (12/06/2026)

### Fixed
- **Lotus no longer closes by itself when switching screens.** Switching quickly between Diary, Home and Tools sometimes closed Lotus suddenly, with no warning. Now, if a screen stumbles, Lotus stays open and keeps the reason in its log so it can be fixed for good.
- **Check-up ring in Tools** only updates while the tab is open.

## 2.0.14-beta "Lotus 1.0.14 Beta" (12/06/2026)

### New
- **Close heavy programs you don't use while playing.** In the Game profile, when the game opens, Lotus closes normally, like the X, the open programs using a lot of memory that don't help the game (browsers, note apps and the like) and shuts down the Android subsystem. When the game closes, they reopen minimized. Steam and other stores, Discord, OBS, music, controller tools, overlays and anything marked "Never shrink" are left alone. The option comes on and lives in Optimize my PC › Adjust the Game profile.
- **Android subsystem in "Close before playing".** If WSA is on your list, Lotus shuts the subsystem down with WSA's own command when the game opens. It starts again by itself when you open an Android app. The shutdown goes through the official Windows shortcut, without the "gfxstream_backend.dll was not found" error box.
- **Also close browsers.** Right below "Close heavy programs", a separate option decides whether Chrome, Edge, Opera, Firefox and other browsers are part of that cleanup. It comes on. Turn it off if you use the browser while playing, such as a guide, a stream or a call.
- **Hide SCSKiller.** In Settings › Games and notices, "Show SCSKiller in the optimizations" hides the "Turn off SCSKiller" button, "Prepare shaders" and the invitation to install SCSKiller, for players who don't use it. Nothing changes in your games.

## 2.0.13-beta "Lotus 1.0.13 Beta" (12/05/2026)

### New
- **Premium look for Tools.** The tab is cleaner: the long notice became the "Nothing changes without your OK" pill (hover to read it all), PC check-up and the Monitor visual studio sit side by side on top, filters and search share one row, followed by three highlights (Smart Cleanup, Memory and Processes and Drivers, with your graphics card and driver version) and two panels of five tools. When filtering, empty panels disappear and the count follows. The check-up ring shows how many items are in order (for example 12/15), never a made-up score.
- **Settings reorganized.** Categories became pills, a "You and Lotus" banner shows your version, "Saved at once" and six shortcuts (profile, welcome, guide, what's new, guided analysis and updates), and the options moved into two panels: "Lotus and Windows" and "Games and notices".
- **Visual studio: "Bring the NVIDIA adjustment into Lotus".** Lotus remembers the picture you see, you select "Restore Defaults" in the NVIDIA Control Panel and Lotus puts the same picture back, now on its own, with backup and undo. Lotus does not change NVIDIA settings.

### Improved
- **Clearer Visual studio.** Cards say "Monitor brightness", "Monitor contrast" and "Digital vibrance" (the same name as the NVIDIA panel), the studio explains when the NVIDIA Control Panel is also adjusting colors, shows "✓ Active" when colors come from Lotus only, and the gamma really on screen.
- **"Animate anyway".** With Windows "Animation effects" off, the animated background stood still with no explanation. The theme studio now says so and offers to animate anyway, in Lotus only; the background still pauses when the window is minimized or a game is open.

### Fixed
- **Color adjustment that vanished silently.** If the NVIDIA panel, the driver, a game or the monitor menu changes the colors afterwards, the studio warns you instead of still saying "Settings confirmed".

## 2.0.12-beta "Lotus 1.0.12 Beta" (11/29/2026)

### New
- **Premium look for Optimize this game.** The window is much larger, almost the whole screen. Choosing a mode now has a large panel for the mode in focus: the screen rate up front, RivaTuner's cap and sync, and an illustrative frame pacing preview marked "Preview · not a measurement". A quick switch on top shows PC mode, Console mode and Custom without changing anything; applying stays on the card buttons.
- **Original art for each mode**, in your theme's colors: a horizon at speed for PC mode, a controller with identical frames for Console mode and a tuning dial for Custom.

### Improved
- **More compact cards.** Each card shows the rate beside its name, a summary and three points. The card in focus gets a glowing bar, and Custom shows the values you saved (rate, cap, limiter and latency).

## 2.0.11-beta "Lotus 1.0.11 Beta" (11/29/2026)

### New
- **"Use this mode" on Custom.** The Custom card has a "Use this mode" button beside "Customize". Inside Customize, "Apply preset" keeps your preset, applies it and takes you back to the cards. Then you can switch between PC mode, Console mode and your preset without setting it up again.

### Improved
- **Front edge by default.** PC and Console modes use RivaTuner's front edge limiter on any card, which keeps the frame time line flattest. Reflex is chosen on its own only with frame generation on NVIDIA. On NVIDIA cards, Custom suggests Reflex for players who prefer less delay.
- **Limiter notice only once.** After a match on an NVIDIA card, Lotus asks a single time whether to try Reflex next time. "Not now" ends the notice for that game.

### Fixed
- **Wrong "In use" badge.** After applying Custom, the badge stayed on Console mode.
- **Card buttons** aligned, with their full text.

## 2.0.10-beta "Lotus 1.0.10 Beta" (11/28/2026)

### New
- **Latency on every Lotus overlay.** The LAT line, only on the Neon before, now shows on every style when the option is on (My games › Overlay), the Lotus window included.

### Improved
- **Latency like the NVIDIA App's.** LAT now shows PC Latency: from the input reaching the PC until the frame goes to the screen. The values are close to the NVIDIA App's, with and without frame generation, and may vary a little from game to game. It works in games with NVIDIA Reflex; without a reading it shows "LAT --".
- **Turning it on or off asks for a single permission.** The first time, Lotus downloads the official PresentMon (1 MB, verified) and uses it inside RivaTuner; turning it off gives everything back. If you already used LAT, press Use on the style once after updating.

### Fixed
- **RivaTuner reopened with the old PresentMon still running.** Lotus also closes the processes in RivaTuner's plugin folder when reopening it.
- **Stuck FPS recordings.** The cleanup before measuring recognizes more names and stops nothing while a measurement is running.

## 2.0.9-beta "Lotus 1.0.9 Beta" (11/28/2026)

### Fixed
- **The Neon overlay's big FPS is RivaTuner's counter again.** It came from PresentMon (frames shown on screen), which sometimes left it empty or flipped between 61 and 76. It is now RivaTuner's standard FPS, steady, and RivaTuner no longer opens PresentMon just for it.
- **Latency on Neon showed only "LAT".** It read Reflex's input marker, which many games (and the overlay preview) do not send. It now uses the start of the game's frame, which always comes with Reflex: "LAT 23 ms" in the preview. Without Reflex it shows "LAT --" (RivaTuner's font did not draw the em dash).
- **Turning latency on or off now applies at once.** RivaTuner reads the overlay layout only when it opens, so you had to switch styles and back. With Neon in use, the switch now reopens RivaTuner by itself (Windows asks for permission once).

## 2.0.8-beta "Lotus 1.0.8 Beta" (11/28/2026)

### Improved
- **"Turn off SCSKiller" now lives in Optimize this game,** right under the mode cards, with the rest of what helps the game run smoothly (it left the game page).
- **FrameGen explained on the card:** ticking it does not turn the generator on in the game; the text says what Lotus changes and, when a mode is already in use, reminds you to press "Apply again".
- **The card in use shows the limiter really saved** for the game (a game set up earlier may stay on front edge).

## 2.0.7-beta "Lotus 1.0.7 Beta" (11/28/2026)

Fixes and additions from the smoothness study of 11/25–11/28/2026 (Stellar Blade, Wukong and Gothic 1 Remake).

### Improved
- **Default RivaTuner limiter.** With an NVIDIA card the default is now RivaTuner's Reflex mode (the best in Wukong and Gothic in the study). With other cards, front edge. Scanline sync is no longer picked by itself, only by hand. Games already set up keep their limiter, and the per-game measurement can still change it.
- **More hooks found in the game folder.** The card that shows files such as SCSKiller's, ReShade's and mods' now also looks for `d3d9.dll` and `winmm.dll`. Each time you turn one off or back on, it is written to the Tools history with the file and the result. Lotus still never turns anything off by itself.

### New
- **"Optimize this game" screen with mode cards.** The graphics recommendations for your PC sit on top. Right below, in "Choose how you play", there are three large cards: **PC mode** (the screen's highest rate, with RivaTuner just under it), **Console mode** (60 Hz with 59.99) and **Custom** (opens the detailed settings: rate, limiter, straight line or lowest latency and the highest latency). Each card says exactly what it will change on your monitor, and the one in use is marked. "I want to use FrameGen in this game" redraws the cards for frame generation. Choosing a mode asks for confirmation, and nothing changes before that. The cards have a gradient background, Lotus's own illustration (monitor, controller and sliders) and follow the colors of the theme you use, light, dark or custom.
- **Notice when the game's limit is below the screen's rate.** "Why is it stuttering?" now notices when the game is held at an FPS limit below the monitor's rate (like Wukong at 60 on a 75 Hz screen, which repeated about 2,000 frames in 2 minutes) and shows the two measured ways out: remove the game's limit and keep RivaTuner just under the screen's rate, or use Modo Console at 60 Hz. When the card's time per frame was measured, Lotus names one: 75 Hz only when each frame takes under about 13 ms. When it was not, it shows both. The processor's time per frame is not in RivaTuner measurements, so the choice looks at the card only.
- **Limiter chosen per game, by measurement.** No limiter suits every game: RivaTuner's Reflex was the worst in Stellar Blade and the best in Wukong and Gothic. With Modo Console on, Lotus measures the limiter in use once, quietly, during play (RivaTuner's counters, no administrator prompt, nothing changes). When the game closes, it offers to try the other one next time and, after both, shows the result and offers the one with fewer frames off the beat and, on a tie, lower latency. Switching only happens when you press the button.
- **"Straight line" or "Lowest latency" in Modo Console.** In each game you can choose the straightest line (default: RivaTuner just under the screen's rate) or the lowest latency (the game's own limiter, with RivaTuner without a limit). In Gothic, on this PC, lowest latency gave 36 ms instead of 46, with a few more doubled frames. The measured latency of each choice shows next to it once measured.
- **Latency per frame in Measure FPS and "Why is it stuttering?".** In games with Reflex, the result now shows the typical latency (median) and the worst moments (p95). PresentMon recordings now read each frame's latency. You can set the highest latency you accept (on the Modo Console card): Lotus says when a measurement goes above it and never suggests limiters or presets above it.
- **Latency on the Neon overlay (optional).** In My Games › Overlay, "Show latency on the Neon style" adds a "LAT 46 ms" line to the Neon card, right under the frame time, in the same style as the rest. The value comes from the game's Reflex as RivaTuner itself reads it, at no cost to the PC. It measures from reading the controller until the card finishes the frame, without the wait for the screen, so it reads a few ms below PresentMon. A game without Reflex shows "LAT —", never a made-up number. It ships off, and off the Neon stays exactly as it was. The line shows the next time RivaTuner opens.
- **Cause of each hitch from the frame itself.** In PresentMon recordings, each frame above 50 ms is now matched with the time the processor and the card spent on it, plus memory and disk in that second. The split between "processor/game" and "graphics card" is more accurate.

### Fixed
- **Game still "open" after a crash.** When a game crashed and left only its error window (like Gothic 1 Remake's `CrashReportClient`), Lotus thought the game was still running: it showed "Playing now", kept the Game profile and the card tuning on, and saved a diary session hours too long. Lotus now recognizes the game by its real executable and ignores the helper programs in its folder (error window, built-in browser, anti-cheat and the small launcher that only starts the game). When only the error window is left, the session ends when the game closed, everything goes back to normal and Lotus's icon by the clock shows that the game crashed. The error window's time does not count in the diary.
- **Modo Console that sometimes did not kick in.** In 2 launches of Gothic the screen stayed at 74 Hz instead of 60 and the game repeated 1 frame in 4, with nothing in the log. Every rate change is now written to Lotus's log (requested, obtained or undone, with the reason and the exact Hz). After the game appears, Lotus checks the real rate for 10 seconds and asks again if it did not stick or went back, at most 3 times. If another program keeps changing it, Lotus stops (no fight) and says so. The rate only goes back when the game closes: Alt+Tab or an error window in front no longer touch it. When Modo Console should be on and is not, Lotus's icon by the clock shows why, with no balloon over the game.
- **RivaTuner closed after a PC restart.** After a restart, MSI Afterburner may open without RivaTuner, and then the FPS limit and Modo Console do not work. When Lotus sees a game open (even from Steam or a shortcut) that depends on RivaTuner, it now opens RivaTuner, checks that it opened and asks you to close and reopen the game (RivaTuner only works in games opened after it). If Windows does not allow it, Lotus says so and does not ask again for 30 minutes.
- **Notices over the game.** The "Session saved to the diary" notice of one session could stay on screen during the next one. With a game open, Lotus now shows no Windows balloon: notices wait until the game closes and come together in one balloon. When a game opens, a balloon still on screen goes away.
- **Frame recording that stopped without a word.** Recordings stuck in Windows (from a Lotus or a measurement closed midway) used up Windows' recording slots and the next ones recorded nothing. Now, when the last recording got no frames or lost events, or a recording was left open, Lotus first closes the stuck recordings that carry its name (only its own; RivaTuner's and other programs' stay). Only in those cases Windows asks for one more administrator permission. The "no frame in 10 seconds" notice stays. The clock of recordings made with PresentMon 2.6's `--date_time`, which came with the time zone reversed, is now corrected when read (Lotus's own recordings do not use that clock).
- **Frame generation assumed on.** In Gothic, turning the generator on through the config file does not really turn it on, and Lotus still trusted only the "I use frame generation in this game" option. Each measurement (Measure FPS and "Why is it stuttering?") now compares the frames shown on screen with the frames the card really drew (from the game's Reflex). When the option and the measurement disagree, the result and the Modo Console screen say so and what to do. When the game has no Reflex, Lotus does not guess.

## 2.0.6-beta "Lotus 1.0.6 Beta" (11/27/2026)

An update focused on smoother games, with fewer hitches and fewer surprises when you sit down to play.

### New
- **"Turn off SCSKiller" button on the game page.** SCSKiller helps prevent stutter by preparing shaders ahead of time, but it leaves its own file in the game folder that, in some games, can cause small hitches. Now you can turn that file off only in the game you want, with one press, and let the game talk straight to the graphics card. It is **optional**: the card explains when it is worth it, nothing changes until you press it, nothing is deleted, and pressing again restores it. It also works with ReShade, OptiScaler and mods that use the same kind of file.
- **Game pictures in large size.** On the game page (in My Games and the Game list), click a picture to see it large, in high definition, filling the window. Use the arrows for the others, and Esc or a click outside to close.
- **Memory compression in Tools › Windows up to date.** Shows whether Windows memory compression and the SysMain service are on (some "optimizers" turn both off) and offers to turn them on, with your confirmation. With them on, Windows makes better use of RAM and has to fetch less from the disk mid-game, which helps most on PCs with 16 GB or less. Undo restores it exactly.
- **The cause of each hitch in "Why is it stuttering?".** Lotus now shows what most likely caused each hitch: full memory, disk, graphics card at its limit, or processor. You see right away where the problem is and get the right tip to fix it.
- **NVIDIA shader cache in Tools › Drivers.** Shows the driver's shader cache size and warns when it is off or small. A good cache keeps the game from preparing the same shaders again, which cuts stutter. Read only: Lotus changes nothing.

### Improved
- **RivaTuner ready before the game.** Lotus now opens RivaTuner as soon as Lotus itself starts, if you use the overlay, Console Mode or the FPS limit. These features then work even when you open the game from Steam or anywhere else. And if a game opens before RivaTuner, Lotus tells you what to do.
- **More reliable frame measurement.** FPS measurement is steadier, and if something blocks reading the frames, Lotus tells you why instead of showing an empty result.

## 2.0.5-beta "Lotus 1.0.5 Beta" (11/23/2026)

### New
- **Overlay shortcut in Lotus.** In My Games › Overlay, pick the key that shows and hides the overlay in game (Scroll Lock, Pause, Ctrl + F10, Ctrl + F11, Ctrl + Alt + F10, Ctrl + Alt + F11 or Ctrl + Shift + O) without opening RivaTuner or MSI Afterburner. The shortcut is kept by RivaTuner itself, so it works even with Lotus closed. If MSI Afterburner already uses a key for this, Lotus shows which one and does not allow the same key, since one program would undo the other. "None" gives back what RivaTuner had before.

### Fixed
- **Overlay on a PC with a freshly installed RivaTuner.** On a computer where RivaTuner was installed but never opened, "Use" on any overlay style showed "The style could not be changed". RivaTuner only creates its profiles folder and plugin list the first time it opens, and Lotus did not expect that. Lotus now creates what is missing and the style works the first time. Tested on a freshly installed, never-opened RivaTuner 7.3.7.

### Improved
- **One click leaves everything ready.** "Use" on any style (not only the premium ones) turns on RivaTuner's overlay editor, turns the overlay display on, sets the style and opens RivaTuner (or reopens it if it was open). All with **a single Windows prompt**; before, a regular PC could show two (one from Lotus and one from RivaTuner). Undo gives back the settings you had.
- **Clearer messages.** If the Windows permission is declined (when using or undoing a style), Lotus says so and explains what to do, including when the account needs an administrator password. If RivaTuner is old and lacks the overlay editor, Lotus asks you to update it, without asking for permission for nothing.

## 2.0.4-beta "Lotus 1.0.4 Beta" (11/22/2026)

### Improved
- **Real FPS on the Lotus Neon overlay.** The big FPS number now shows how many frames **appear on screen** (RivaTuner's own PresentMon), not how many the game sends. With frame generation, frames are sent in bursts and the old number and graph could mislead. The Framepacer graph and the other numbers are still measured frame by frame to stay fluid; with frame generation the graph may still turn into a solid block at times, which is how RivaTuner measures, while the picture on screen stays smooth.
- **Hint when picking the overlay.** In My Games › Overlay, the Lotus Neon tile says it is the best choice if you play with frame generation.

## 2.0.3-beta "Lotus 1.0.3 Beta" (11/22/2026)

### New
- **Frame generation without G-Sync/FreeSync.** Tick "I use frame generation in this game" and save with Automatic mode. On an NVIDIA card and a monitor without G-Sync/FreeSync, Lotus turns on the **NVIDIA driver's V-Sync for that game only** and **RivaTuner's Reflex limiter just under the monitor's real rate**. With frame generation on, games lock their own V-Sync, and without it frames arrived in pairs with tearing (it looked like half the FPS). Lotus saves how things were first; Restore or Turn off puts RivaTuner and the driver's V-Sync back exactly as before.
- Measured in Gothic 1 Remake (RTX 5060, 75 Hz monitor without G-Sync, walking and turning the camera): **no tearing, a flat frametime line (worst 1% at 13.6 ms) and 59 ms PC latency**. In the same test, the old mode (Reflex without V-Sync) showed paired frames with tearing; scanline sync (tear line off screen) was smooth but at 105 ms; 60 Hz with frame generation had the same stutters and 67 ms.

### Improved
- **Ticking frame generation** on the game's presentation card switches pacing back to Automatic (the only one that works with frame generation on NVIDIA) instead of failing on Save.
## 2.0.2-beta "Lotus 1.0.2 Beta" (11/21/2026)

### New
- **Free memory when a game opens** (Game profile, on by default, switch in "Adjust the Game profile"). Once, when the game opens: idle programs give their RAM back to Windows (the game, the foreground window, Windows, drivers, anti-cheat, Steam/launchers, Discord and OBS are left alone), Wallpaper Engine pauses and only the programs **you** put in "Close before playing" close normally, like clicking X. When the game closes, Wallpaper Engine plays again and those programs reopen minimized. No administrator and no Windows cache purge. The memory freed is actually measured and shown in a notice inside Lotus itself when you come back to it ("In your Stellar Blade session, Lotus freed 2.4 GB of RAM for the game"), and kept in the Tools history.
- **Never shrink.** In Tools › Free memory for gaming, the shield next to each program keeps it out of the memory freeing: it is not trimmed, closed or paused (for example, the music app you listen to while playing).
- **Memory tip in games (16 GB or less).** In "Optimize this game", PCs with 16 GB of RAM or less get a tip to free memory before playing, saying whether the Game profile already does it. It moves up the list when the game recommends more RAM than the PC has. In a Stellar Blade test on 16 GB of RAM, stutters followed free RAM dropping close to zero.
- **Lighter Lotus in the tray.** When it goes to the tray, Lotus gives the memory it is not using back to Windows. Measured on the test PC: from 337 MB to 27 MB in RAM right after (about 80 MB after 30 s). Everything comes back when the window opens.

### Improved
- **Steadier Console Mode.** Without FreeSync/G-Sync, RivaTuner is back just under the real 60 Hz (59.99). With a limit exactly equal to the monitor rate, frames queued behind V-Sync and the framepacer line wobbled. In a Stellar Blade test, 59.99 kept the line flat (1% low 60, 0.1% low 55).
- **One limiter only.** When RivaTuner already paces an Unreal game, applying Lotus settings now turns the game's own FPS limit off (unlimited) instead of setting the same value in both.

## 2.0.1-beta "Lotus 1.0.1 Beta" (11/21/2026)

### Improved
- **Console Mode.** The "60" button on the FPS limit card is now called Console Mode (with the controller icon). On, it sets 60 FPS in the game **and in RivaTuner** (RivaTuner used to stay at 59.99) and brings pacing back to Fluid, like a console: every frame stays on screen for the same time. Without FreeSync/G-Sync, the monitor still switches to 60 Hz only while the game is in front. Turning it off brings back what was there before. If you use frame generation in the game, Lotus keeps the mode that works with it.

## 2.0.0-beta "Lotus 1.0 Beta" (11/20/2026)

### Important announcement
- **Lotus is out of alpha: this is Lotus 1.0 Beta.** Everything built during the alphas (reversible optimization, My Games, per-game graphics settings, Lotus Score, Tools, Save backup and the diary) is now ready for everyday use. Thank you to everyone who tested it!
- **Updates will be further apart.** From now on, new versions come out with more time between them: each one more complete and better tested. Important fixes still come out as soon as they are needed.
- **Your Lotus updates to the beta on its own**, just like before: your games, diary, achievements and settings stay as they are.

### New
- **Animated opening.** A lotus flower drawn in the app itself opens petal by petal, with a golden glow and the logo. Full (about 3 s) the first time and after each update, short (about 1.4 s) the other times. Click or Esc skips it; Settings › "Opening animation" turns it off.
- **Meet Lotus.** A guide with one page for each part of the app (Optimize, My Games, Lotus Score, Tools, Save backup and My diary), each with a short animation, plain text and a button to try it right away.
- **First launch in one place.** In the same guide you pick the language (Português or English), connect your Steam account or choose a name and photo, pick a theme and color (with a live preview) and, if you want, connect Google Drive for save backups.
- **What's new.** After each update, Lotus shows what changed in that version (no internet needed). You can see it again in Settings › "Meet Lotus".

### Fixed
- The yellow warning about switching Hz no longer appears for no reason: not when an administrator window (Task Manager, installers) is in front, and not when the game is already at the right Hz.
