# SnapNote Build Log

A chronological record of decisions and observations while building SnapNote. Newest entries at the bottom.

These entries were reconstructed on 14 December 2026 from the Claude Code build sessions on my Windows PC, the repository's commit history and pull requests, and the code. The very first Snap to Chat build and the 0.3 to 0.7 work happened in sessions that are not on that PC, so those entries rely on what the commit messages and docs record. Times are IST.

---

## Entry 1: Snap to Chat, the starting point (before 25 November 2026)

**A C# tray app built with the compiler Windows already has.** The first version was called Snap to Chat. A hotkey (Win+Shift+A) let you select part of the screen and open an editor with rectangles, arrows and one note box; Ctrl+Enter copied the image, and the next paste put in the image and then the note. It was compiled by a `setup.bat` using the C# compiler that ships with Windows, so it needed no install, and it already followed my Linework design system.

## Entry 2: The hotkey that did nothing, and a bubble per highlight (25 November 2026, 22:13)

**Three complaints at once: the shortcut did not work, the red selection box looked wrong, and one note was not enough.** The hotkey turned out to be a conflict, not a crash. The app was running, but Windows refused to register Win+Shift+A because something else already held it, and the toast saying so was easy to miss. Alternatives were tested on the PC and Win+Shift+C ("C for chat") was chosen, with fallbacks.

**Multiple highlights usually mean multiple pieces of feedback.** That was my reasoning for asking for a see-through bubble with a pointer for each highlight, rather than a single note for the whole image. Highlights became ink lines with a white halo and a number badge, with the area outside them slightly dimmed. Each gets a numbered frosted bubble: Enter finishes a comment, click to edit, drag to move. The bubbles are drawn into the copied image, and small captures grow so the bubbles fit. The paste text became the overall question first, then a numbered list matching the bubbles.

**Renamed to SnapNote, with a Save button.** Because the tool is also useful for making notes on a screenshot for myself, not only for chats, I agreed to the name SnapNote and it got Save (Ctrl+S), which writes a PNG and a text file side by side. It also got its own taskbar identity, so it shows up like Snipping Tool does. Several defaults in this round (the hotkey, ink as default colour, the dimming, the save folder, the paste format, a short delay before the text paste) were choices made during the build rather than things I specified, and are easy to change in `settings.ini`.

## Entry 3: Curved arrows (25 November 2026, 22:33)

**Arrows got three nodes so they can bend around things.** I described the behaviour I wanted: pulling the middle node gives one curve, pulling an end node gives a double bend. It was built as a smooth spline through the three points, and each arrow gets a numbered bubble at its tail. Arrows and highlights share one numbering, so the list in the paste stays in order.

## Entry 4: A Mac version in one Swift file (26 November 2026, 10:15)

**There was no Mac version, so one was written without a Mac to test on.** It is a native AppKit menu bar app in a single `main.swift`, built by `Set up SnapNote.command` with Apple's Command Line Tools and ad-hoc signed. The hotkey is Control+Shift+S because Command+Shift+3, 4 and 5 belong to macOS. It was committed marked as untested on a Mac, which turned out to matter (Entry 7).

## Entry 5: Hairline animations, chosen from a preview (26 November 2026, 10:18 to 11:08)

**I could not judge the animation ideas from descriptions, so I asked to see them first.** Five ideas were proposed, and since I was not sure how they would look, an animated preview page was made for them. I picked two and asked for one of two others, and the app got marks that draw themselves in, a paper plane on Copy, a tray on Save, and a breathing bubble while it waits for the paste. Crop marks on capture and springy arrows were dropped. The first cut felt a little too quick to me, so it was slowed by about 15 percent. Animations turn off with `Animations=false` or when the system's animation effects are off.

**Start at sign-in, once I said it was a problem.** Having to open SnapNote before the hotkey worked was a real friction. It had been offered earlier and was held until I agreed, then a Startup shortcut was added that launches it quietly into the tray, with a script to remove it.

## Entry 6: Published, then the logo (26 November 2026, 11:14 to 11:44)

**Before publishing, the two versions were not in sync.** The Mac version lacked the animations, so they were ported before the first push. The repository went up with `windows/` and `mac/` folders, built files and personal settings left out, and an MIT licence.

**The logo was missing from inside the apps.** I was surprised it was not there yet. It now appears in the editor's top bar, the toasts and the Windows tray icon. The Mac menu bar keeps a one-colour template glyph, because macOS expects menu bar icons to be monochrome.

## Entry 7: Black screenshots on the first real Mac run (26 November 2026, 12:15)

**Every capture on the Mac came back black.** macOS ties the Screen Recording permission to the exact signed build, and an ad-hoc signed app rebuilt from source looks like a new app each time, so the permission I had granted no longer applied. The fix had several parts: on macOS 14 and newer the screen is captured with ScreenCaptureKit instead of the `screencapture` tool, an all-black capture now shows steps to allow Screen Recording again, setup clears SnapNote's stale permission entries after a rebuild, and each capture is logged. The minimum macOS went up to 12.3. It worked on the next try and the README was marked as tested on a Mac, with the README saying exactly what was tested.

## Entry 8: macOS kept switching desktops (27 November 2026, 07:56 to 08:03)

**After a capture, macOS slid me to the desktop on the left.** The first fix told the editor window to open on the active Space, including over full-screen apps, and made SnapNote join the Dock only after the window was showing. I tested it and the problem was still there. The cause was the switch itself: turning from a menu bar app into a Dock app while the editor opened was what made macOS change desktops. The second fix keeps SnapNote a menu bar app the whole time, with a `ShowInDock=true` setting to bring the Dock icon back, and logs whether the editor opened on the current desktop. The same check was later applied to DeckDrop's Mac version.

## Entry 9: The Keychain prompt and in-app updates, 0.3 and 0.4 (1 December 2026)

**A Keychain prompt kept coming back on the Mac.** Version 0.3 fixed it. Per the commit, it was another side effect of ad-hoc rebuilds: macOS saved window state on quit using a Keychain key, and a rebuilt app was never trusted to read it, so "Always Allow" never stuck. SnapNote now saves no window state.

**Updates without shipping binaries.** Version 0.4 added in-app updates on both platforms. The app checks the repository's latest release at launch and every six hours, offers "Update to x.y", downloads the release's source, swaps its platform files, rebuilds with the existing setup script, and restarts, restoring the previous files if the build fails. `RELEASING.md` explains how to publish a release. This fits the build-from-source model instead of fighting it.

**Opening the app no longer starts a capture.** The same release added a home window: a Capture button that does exactly what the hotkey does, recent snips from the save folder, the main settings as switches that apply at once, and update status. On the Mac, launching no longer asks for permission up front; the window offers to allow Screen Recording instead. The Mac setup also learned to fall back to an older installed SDK when the default one is too new for the compiler.

## Entry 10: Snip previews, capture defaults, and asking once, 0.5 to 0.7 (1 to 2 December 2026)

**0.5 made recent snips useful.** Snips open in an in-app preview with zoom and pan, Copy, Mark up and Delete, and arrow keys step through them. Update notices appear without being asked for, once per version with a daily reminder, and the home window layout was tidied.

**0.6 changed how a capture starts.** A capture now begins with nothing selected and only a drag selects an area, while Enter takes the whole screen. A repository with no published release now reads as up to date instead of as an error.

**0.7 stopped asking for Screen Recording on every hotkey press.** On the Mac the permission only reads as granted after a relaunch, so SnapNote kept asking. It now asks once per run and offers Restart SnapNote. Snip tiles on the home window grow to fill it.

## Entry 11: "I can't find SnapNote on this PC" (7 December 2026)

**It was installed and running, just invisible.** The only shortcut was the Startup one, so there was no Start menu entry to search for. The PC was still on 0.2. It was upgraded to 0.7 from the release tag, keeping `settings.ini` and adding the new settings, with the old version backed up first, and Start menu and Desktop shortcuts were added.

## Entry 12: Permissions that survive updates, 0.9 (15 December 2026)

**Every Mac update asked for Screen Recording again, and the old switch looked on but did nothing.** Both came from ad-hoc signing: each rebuild had a new signature, so macOS treated it as a new app and kept a dead entry for the old one. The 0.2-era fix, a custom signing keychain, had caused repeated Keychain prompts, so SnapNote went back to ad-hoc and accepted the re-ask. File Scout later showed a way without prompts: a self-signed certificate in its own keychain that stays off the keychain search list, joins the list only for the moment of signing, and needs no trust step. SnapNote 0.9 does the same. Setup makes "SnapNote Local Signing" once (`Make SnapNote signing certificate.command`), signs every build with it, and only clears SnapNote's privacy entries when the signature requirement changes. The first certificate-signed build asks one last time; later updates keep the permission.

## Entry 13: About and how to use, 0.9.2 (15 December 2026)

**I asked for a quick way to see what each app is, what it does and how to use it.** SnapNote had no About at all. Both versions now have an **About & how to use** card in the Linework style: what SnapNote is, what it does, five steps from capture to paste, the shortcuts (with the hotkey SnapNote actually got), a few things worth knowing, the version, the licence and a link to the source. It opens from **How to use** next to Settings in the SnapNote window, from the menu bar or tray menu, from SnapNote > About SnapNote on a Mac (⌘?), and with F1 in the Windows window.

## Entry 14: The crosshair that vanished at the top edge, 0.9.3 (31 December 2026)

**I noticed that the crosshair disappears when the pointer goes to the top of the Mac's screen.** A small test app running the real selection screen showed why: as the pointer reaches the menu bar strip, macOS makes the app that was in use before the capture active again, although the selection screen covers everything. macOS ignores the pointer of an inactive app, so the crosshair became an arrow and stayed one, and the overlay lost the keyboard too. Hiding the menu bar did not help. SnapNote now takes active status back whenever it loses it while you are selecting, and keeps its crosshair even during the switch. `mac/checks/cursor-check.sh` repeats the test.
