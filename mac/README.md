# SnapNote for Mac

**Snap it, mark it, share it with AI or save it.**

Take a screenshot, highlight the spots you care about, write a comment on each one, then paste it all into any AI chat (Claude, ChatGPT, Gemini…) with a single ⌘V, or save it as a note. SnapNote lives in the menu bar. Everything stays on your Mac.

> **Tested on a Mac** (November 2026): setup and capture work. If something misbehaves on your Mac, the checklist at the end says what to look at, and `snapnote.log` in this folder records each capture.

## What you need first

1. **macOS 12.3 (Monterey) or newer.** Apple silicon or Intel. On macOS 14 (Sonoma) and newer SnapNote captures the screen with Apple’s ScreenCaptureKit.
2. **Apple's Command Line Tools** (free, from Apple). If they are missing, setup opens Apple's installer for you. Run setup again when that finishes. You do not need the full Xcode.

Nothing else is downloaded. No Python, no Homebrew.

## Set up (once)

1. Unzip and put the **SnapNote** folder somewhere it can stay, for example **Applications** or **Documents**.
2. Right-click **Set up SnapNote.command** and choose **Open**, then **Open** again. (macOS asks because the script isn't from the App Store.)
3. A Terminal window builds **SnapNote.app** in this folder (about 30 seconds) and opens it.
4. **Allow Screen Recording.** The first capture asks for it. Turn SnapNote on under **System Settings > Privacy & Security > Screen & System Audio Recording** (called **Screen Recording** on older macOS). Then click **Restart SnapNote** on the Home window (or quit SnapNote from its menu bar icon and open **SnapNote.app** again). SnapNote asks macOS only once per run; after that, Home shows **Open Settings** and **Restart SnapNote**.
5. **Optional, for one-⌘V pasting:** the first time you use **Copy for chat**, macOS asks to let SnapNote control your computer. Turn it on under **Privacy & Security > Accessibility**. Without it, SnapNote puts the image and text on the clipboard together instead.

Leave SnapNote.app inside the SnapNote folder, because its `settings.ini` sits next to it.

## Use it

Opening SnapNote.app (or **Open SnapNote** in the menu bar menu) shows the **SnapNote window**: a **Capture** button, your **recent snips** (click one to preview it), and a **Settings** button (switches, the settings file and updates). A small line drawing at the top answers your pointer. Opening SnapNote never starts a capture by itself. Started as a login item, it waits quietly in the menu bar.

1. Click **Capture** in the SnapNote window, or press **⌃⇧S** (Control+Shift+S) anywhere (it does exactly the same), or choose **Capture** from the menu bar icon. The screen freezes.
   - **Drag** to select an area (nothing is selected until you do), **Return** for the whole screen, **Esc** to cancel.
2. In the editor (it opens on the desktop you're on; SnapNote stays in the menu bar, not the Dock):
   - Drag on the image to draw a **Highlight**. A frosted comment bubble pops up next to it, numbered to match. Type your comment. **Return** finishes it, and **Shift+Return** adds a line.
   - **Arrow** draws an arrow, and it gets its own numbered bubble at its tail. Click an arrow to show its three round nodes. Pull the **middle** node to curve the whole arrow one way, or node **1 or 3** to give it a double bend. Pulled nodes turn solid, and clicking one without dragging lets it go back.
   - Click a bubble (or inside a highlight) to edit it, drag a bubble to move it, and click its **×** to remove that mark. The dots pick the colour (ink, blue, red). **⌘Z** undoes the last mark.
   - The box at the bottom is for your overall question (optional).
3. Then choose:
   - **Copy for chat** (⌘Return): click into your AI chat box and press **⌘V once**. The screenshot (with marks and bubbles) pastes, then your question and a numbered list of your comments are pasted for you.
   - **Copy image only** (⌘⇧C): just the marked-up screenshot.
   - **Save** (⌘S): the marked-up screenshot as a PNG plus a .txt with your question and comments, in **Pictures/SnapNote**. The menu bar icon's **Open saved notes** opens that folder.

What gets pasted as text looks like this:

```
Why is this button greyed out?

About the numbered areas in the screenshot:
1. This header wraps onto two lines.
2. This should point here instead
```

**Put note inside the image** writes your overall question as a caption under the screenshot instead, so one plain paste carries everything.

## Little animations

SnapNote plays a few quick line drawings, each once, when you do the thing it belongs to:

- **Drawn-in marks:** a finished highlight or arrow draws its own line, the number badge drops in and the bubble unfolds out of its pointer.
- **Paper plane:** Copy for chat folds the marked-up screenshot into a paper plane that flies to the corner where "Ready to paste" appears.
- **Tray:** Save drops the screenshot into a little tray before "Saved" appears.
- **Waiting bubble:** while SnapNote waits for your ⌘V, the bubble on its menu bar icon breathes. After the paste it shows a tick for a moment.

They are off when **Reduce motion** is on (System Settings > Accessibility > Display), or when you set `Animations=false` in settings.ini.

## Start with your Mac (optional)

**System Settings > General > Login Items**, click **+** and pick **SnapNote.app**.

## Previewing snips

Click a snip under **Recent snips** to open it in SnapNote. It fits the window; click it (or press Space) to see it at 100% and drag to look around. Its note is underneath. From there you can **Copy** it with its note (one paste, like the editor), **Mark up** it again in the editor (what you copy or save becomes a new snip), show it in its folder, or delete it (it goes to the Trash, so you can get it back). Left and Right step through your snips; Esc closes.

## Updates

SnapNote checks GitHub for a newer version shortly after it starts, every few hours, and when you open the SnapNote window. When there is one, it tells you without being asked: a notice in the corner (click it to see what's new), and the update card the next time you open the SnapNote window. It reminds you at most once a day, and the menu bar menu shows **Update to 0.x…** in place of **Check for updates**. Click it to see what's new, then **Update now**: SnapNote downloads the new version, rebuilds itself in this folder (about 30 seconds, no Terminal window) and opens again. Your settings.ini and saved notes stay as they are.

Because SnapNote is rebuilt on your Mac, macOS treats the new build as a new app: allow it again under **Privacy & Security > Screen & System Audio Recording** (and **Accessibility** for SmartPaste), then quit and reopen SnapNote. If the build fails, the previous version is put back and opened, and `update.log` in this folder says what happened.

To stop the automatic checks, set `CheckForUpdates=false` in settings.ini. **Check for updates** in the menu still works.

## Settings

Menu bar icon > **Edit settings** opens `settings.ini`: hotkey, SmartPaste timing, default colour, theme (auto, light or dark), where Save puts files (`SaveFolder`, empty = Pictures/SnapNote), and whether every copy is also kept there for Recent snips (`KeepHistory`, on by default). The main switches are also under **Settings** in the SnapNote window, where changes apply straight away. After editing, quit SnapNote from the menu bar and open it again.

The hotkey is **Control+Shift+S** because ⌘⇧3, 4 and 5 belong to the Mac's own screenshot tool, and Control shortcuts rarely clash with apps. If another app has it, SnapNote tries Control+Option+S, Control+Shift+X and Control+Option+A, and tells you which one it got.

## If something goes wrong

- **macOS switches to another desktop when the editor opens:** send `snapnote.log` from this folder to Claude. It notes whether the editor opened on your current desktop. `ShowInDock=false` in settings.ini (the default) keeps SnapNote out of the Dock, which avoids the usual cause.

- **"cannot be opened because it is from an unidentified developer":** right-click the file, choose **Open**, then **Open**. Or allow it in **System Settings > Privacy & Security**.
- **Setup says the build failed:** copy the red messages from Terminal and send them to Claude. This version hasn't been built on a Mac yet, so a small fix may be needed.
- **macOS asks for your Keychain password for SnapNote:** older builds (0.2 and before) let macOS save SnapNote's window state on quit, which macOS encrypts with a key in your login Keychain ("Apple Persistent State Encryption"). Because SnapNote is signed for your Mac only, each rebuild looks like a new app, so "Always Allow" never stuck. SnapNote 0.3 saves no window state, so the prompt stops. Run setup again to rebuild. If a prompt still appears, click **Deny** (SnapNote works without it) and tell Claude which Keychain item it names.
- **The captured screen is black:** macOS isn't letting SnapNote see the screen, usually because SnapNote was rebuilt after you allowed it (macOS treats the rebuilt app as a new one). In **System Settings > Privacy & Security > Screen & System Audio Recording**, select SnapNote and remove it with the **minus** button, add **SnapNote.app** again with **plus** and turn it on, then quit SnapNote from the menu bar and open it again. Running setup again also clears the old entry, so macOS asks afresh. `snapnote.log` in this folder records each capture (method, size and brightness), which helps if it still fails.
- **The capture shows only your wallpaper, or a "Could not capture" message:** Screen Recording isn't allowed yet. See step 4 above, then quit and reopen SnapNote.
- **Pressing ⌘V pastes only the image:** allow SnapNote under **Accessibility** (step 5), or raise `SmartPasteDelayMs` in settings.ini (try 700).
- **SnapNote keeps saying Screen Recording is off, but the toggle is on:** the toggle belongs to an older build with a different signature. Remove SnapNote from the list with **–**, press the shortcut and allow it again, then click **Restart SnapNote**. Since 0.9 this should happen only once, on the first build signed with the SnapNote certificate (see below).
- **Permissions and updates:** setup signs SnapNote with its own self-signed certificate, "SnapNote Local Signing", made on your Mac the first time setup runs (`Make SnapNote signing certificate.command`, no prompts, no Apple account). It lives in its own keychain in `~/Library/Application Support/SnapNote/signing/`, which is not on your keychain list, so nothing else sees it. Every build carries the same signature, so macOS keeps Screen Recording and Accessibility across updates. Setup prints `Signed: SnapNote Local Signing` (or `ad-hoc` if the certificate couldn't be used, in which case macOS asks again after each rebuild). To go back to ad-hoc signing, delete that signing folder and run setup again.

## What to check on your Mac (first run)

1. Setup finishes without a red `[!]` line, and **SnapNote.app** appears in the folder with the SnapNote icon (black tile, crop marks, red note bubble).
2. A crop-marks icon appears in the menu bar, and a card at the top right says "SnapNote is running". There is no Dock icon.
3. After allowing Screen Recording and reopening, **⌃⇧S** freezes the screen with a dark tint and a hint pill at the top. Dragging shows an ink outline with square handles and a pixel size. Nothing is selected until you drag.
4. Releasing opens the editor at the image's actual size, on the same desktop: macOS does not switch desktops. The top bar shows Highlight, Arrow, three colour dots, Undo and the tagline.
5. Drawing a highlight dims the rest of the image slightly and pops up a frosted, see-through bubble with a pointer and the number 1. Typing goes into the bubble.
6. Drawing an arrow gives it bubble 2. Clicking the arrow shows three nodes. Dragging the middle node curves the arrow, and dragging an end node makes an S-shape.
7. **⌘Return**, then **⌘V** in a chat box: the picture pastes, and a moment later the numbered text pastes (after allowing Accessibility).
8. **Save** puts a PNG and a .txt in Pictures/SnapNote, and the picture has the bubbles in it.
9. The animations play: a new highlight draws itself in, Copy for chat sends a paper plane to the top-right corner, Save drops the picture into a tray, and the menu bar bubble breathes until you paste.
10. With two displays, capture works on the display under the pointer. (The display numbering is a best guess.)

## What's in this folder

- `Set up SnapNote.command` one-time setup: builds `SnapNote.app` from `main.swift` with Apple's Swift compiler
- `main.swift` the whole app (AppKit): menu bar icon, hotkey, capture, editor, bubbles, copy and save. Styled with the Linework design system. Fonts fall back to the Mac system fonts when Hanken Grotesk and JetBrains Mono aren't installed.
- `AppIcon.icns`, `app.png` the app icon
- `settings.ini` is made on first run, next to SnapNote.app
