# Publishing a SnapNote update

The Windows and Mac apps check this repository's **latest GitHub release**. When its tag is newer than the version they run, they offer the update in their menu, and **Update now** downloads that release's source code, swaps in the `windows/` or `mac/` files and rebuilds. No built files need to be attached to the release.

Both apps share one version number.

## Steps

1. Raise the version in all three places (for example 0.4 to 0.5):
   - `windows/src/Program.cs`: `public const string Version = "0.5";`
   - `mac/main.swift`: `let appVersion = "0.5"`
   - `mac/Set up SnapNote.command`: `CFBundleVersion` and `CFBundleShortVersionString`
2. Commit and push to `main`.
3. On GitHub, open **Releases > Draft a new release**. Create the tag `v0.5` on `main`, give it a title, and write the notes. The notes appear under "What's new" in the update card, so keep them short and written for people using the app (plain text reads best; Markdown symbols are shown as typed).
4. Click **Publish release**. Apps that are running pick it up within a few hours, or right away with **Check for updates**.

Do not mark it as a pre-release or draft: the apps only read the release GitHub calls "latest".

## Notes

- A release for one platform still updates both, because both read the same tag. If only the Mac changed, Windows simply rebuilds the same code, which is harmless.
- On a Mac, setup signs SnapNote with a self-signed certificate it makes once on that Mac ("SnapNote Local Signing"), so Screen Recording and Accessibility survive updates. Only the first certificate-signed build (0.9, or the first build on a new Mac) asks again. If the certificate can't be used, setup falls back to ad-hoc signing and macOS asks after every update.
- `update.log` in each SnapNote folder records every check that failed and every install step.
- Versions before 0.4 have no updater. Update those once by hand (download the repository, copy the `windows/` or `mac/` files over the old ones, run setup again).
