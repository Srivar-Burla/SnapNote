# SnapNote: Product Context

## Origin

Most of my feedback to AI tools is about something on screen: this button is misaligned, this chart label is wrong, this error appeared here. The usual loop is to take a screenshot, paste it into the chat, then type a paragraph describing which part I mean. With more than one issue in the same screenshot, the description gets long and the model has to guess which sentence refers to which area.

SnapNote started as "Snap to Chat", a small Windows tray tool for exactly that loop. In my words at the time, it was built for easier conversations and feedback with AI, and it also makes it very easy to make notes about a screenshot and save them. That second use is why it was renamed and got a Save button. The README keeps the one-line pitch: a friendlier Snipping Tool for when you are working with AI tools.

## The user and the job

The user is anyone who gives visual feedback to an AI chat (Claude, ChatGPT, Gemini) or wants to annotate a screenshot for themselves. The job: "point at several things on my screen, say one thing about each, and get all of it into the chat in one paste, without the model guessing what I meant."

## Product decisions and tradeoffs

**One mark, one numbered comment.** Each highlight or arrow gets a numbered frosted bubble, and highlights and arrows share one numbering. When I highlight several areas it usually means I have feedback on several things, so the comment lives next to the thing it is about, in the image, and is repeated as a numbered list in the text.

**One paste puts in both the image and the text.** Copy for chat puts the marked-up image on the clipboard, and the next paste adds the overall question and the numbered comments as text right after it. The model gets the picture and a list whose numbers match the bubbles.

**Arrows you shape, not just straight lines.** Arrows have three nodes. Pulling the middle node curves the arrow, and pulling an end node gives a double bend, so an arrow can reach around other content to the thing it points at.

**No-install builds on both platforms.** On Windows, SnapNote is C# WinForms compiled by `setup.bat` with the C# compiler that already ships with Windows. Nothing is downloaded or installed. The cost is being limited to an old C# language version. On a Mac it is a single AppKit Swift file built by a setup script with Apple's free Command Line Tools, ad-hoc signed for that machine. No Xcode project and no developer ID. The cost is that macOS treats each rebuild as a new app, which caused most of the Mac bugs in the build log: lost Screen Recording permission, repeated Keychain prompts, and having to allow permissions again after an update. Since 0.9 setup signs with a self-signed certificate made once on the Mac and kept in its own keychain off the search list, so every build has the same signature and permissions survive updates, still without a paid developer ID.

**Platform conventions over consistency.** The Windows app lives in the tray with Win+Shift+C (Win+Shift+A was taken); the Mac app lives in the menu bar with Control+Shift+S because Command+Shift+3, 4 and 5 belong to macOS. The Mac menu bar keeps a one-colour template icon as macOS expects, while the full logo appears in the editor and toasts.

**Self-updating without shipping binaries.** Both apps check the repository's latest GitHub release at launch and every six hours. Updating downloads the release's source, swaps the platform's files, rebuilds with the same setup script, and restarts. If the build fails the previous files are restored, and each step goes to `update.log`. This keeps the "built on your own machine" model and avoids signing and hosting binaries, at the price of a rebuild on every update.

**A home window, and opening the app never starts a capture.** Early versions captured as soon as you opened them. Version 0.4 added a home window with a Capture button, recent snips, settings as switches and update status, so opening the app is safe and the hotkey is the way to capture.

**Small animations that turn off.** Marks draw themselves in, a paper plane flies on copy, a tray appears on save, and a bubble breathes while waiting for the paste. They follow the Linework design system and switch off with the system's reduce-motion setting or `Animations=false`.

### Rejected or changed

The original red selection rectangle and single note box were replaced by design-system highlights with a bubble per area. Of five animation ideas, two (crop marks on capture and springy arrows) were dropped. On the Mac, becoming a Dock app while the editor was open was tried and then reverted, because it made macOS switch desktops.

## Build plan

- [x] Hotkey capture, highlights with numbered frosted bubbles, overall question
- [x] Curved three-node arrows with their own bubbles
- [x] One-paste copy for chat, Save as PNG plus text
- [x] Renamed from Snap to Chat to SnapNote
- [x] Mac version as one Swift file
- [x] Hairline animations, with reduce-motion support
- [x] Start at sign-in on Windows
- [x] Logo in the apps
- [x] ScreenCaptureKit on macOS 14+, black-capture detection
- [x] Editor stays on the current Space on macOS
- [x] Keychain prompt fix on macOS (0.3)
- [x] In-app updates and home window (0.4)
- [x] Snip previews and update notices (0.5)
- [x] Capture starts with nothing selected (0.6)
- [x] Screen Recording asked once per run on macOS (0.7)
- [x] Permissions survive updates on macOS: stable self-signed certificate (0.9)
- [x] "Put notes inside the image" switch off keeps comment bubbles out of the pasted image (0.8)
- [ ] Confirm markup, copy and save end to end on a Mac
- [ ] Start at login on the Mac without a manual Login Items step

## What this demonstrates

Finding a small, frequent friction in my own work with AI and building the narrowest tool that removes it. Choosing a distribution model (build from source with what the machine already has) and then owning its consequences, from the Mac permission bugs to an updater designed around rebuilding instead of shipping binaries. Iterating on direct feedback, including the times the first fix did not work.
