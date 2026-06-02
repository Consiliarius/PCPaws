# PCPaws

A small Windows 11 tray utility that detects "cat typing" and locks the
workstation if you can't prove you're human within 5 seconds.

When a cat walks across your keyboard it leaves a recognisable signature:
broad simultaneous keypresses on physically adjacent keys, long key-holds,
no bigram structure, no backspace corrections. PCPaws scores those features
in a 1-second sliding window. If the score crosses a threshold it pops a
foreground **"I am not a cat"** dialog. Click it with the mouse within
5 seconds or the workstation locks (equivalent to Win+L).

The detection rules are not hidden — every threshold and weight lives in
`config.toml` next to the executable. Tweak, save, choose **Reload config**
in the tray menu.

## Status

v0.1. Rule-based detector tuned against the published characteristics of
PawSense and similar prior art (see *Research* below). Good enough to catch
obvious paw events without false-firing on normal typing or chord shortcuts.

## Requirements

* Windows 11 (Windows 10 should also work)
* No installer — single portable exe
* No admin required

## Build

```powershell
git clone https://github.com/<you>/PCPaws
cd PCPaws
dotnet publish -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true
```

Output: `bin/Release/net9.0-windows/win-x64/publish/PCPaws.exe`
(plus `config.toml`). Copy both to any folder and run. Add a shortcut to
`shell:startup` if you want it to launch with Windows.

CLI:

```
PCPaws.exe [--config <path-to-config.toml>]
```

## Tray menu

* **Pause / Resume detection**
* **Reload config** — re-reads `config.toml`
* **Open config file** — opens in your default editor
* **Test challenge** — fires the dialog so you can verify the locking flow
* **Exit**

## How detection works

Every keystroke is fed into a 1-second sliding window. On each event the
detector evaluates these features and sums the weighted contributions:

| Feature             | What it captures                                  | Default weight |
| ------------------- | ------------------------------------------------- | -------------- |
| Burst size          | 3+ keys within 80 ms                              | 0.5 per extra  |
| Locality            | All burst keys within ~2.5 key widths             | 0.5            |
| Fast burst interval | Mean inter-key interval < 40 ms                   | 0.3            |
| Long dwell          | Any key held > 300 ms                             | 0.4            |
| Auto-repeat run     | Same key down 6+ times consecutively              | 0.4            |
| Modifier noise      | Shift/Ctrl/Alt/Win without a shortcut, in a burst | 0.2 × count    |
| Backspace relief    | Subtracts from score (humans correct typos)       | −0.3 × count   |

Score ≥ `score_threshold` (default 1.0) ⇒ challenge dialog.

## Privacy

PCPaws installs a low-level keyboard hook (`WH_KEYBOARD_LL`), which sees
every keystroke on the system. It does **not** store, log, or transmit
keystrokes. Only the rolling timing window is held in RAM and overwritten
once per second. The source for the hook and detector is in [`src/`](src/);
you can audit it before running.

## Caveats

* Fullscreen games with rapid chord-mashing can look paw-like. Add the
  offending exe to `ignore_processes` in the config.
* If an elevated app has focus and you're running PCPaws un-elevated,
  PCPaws can't suppress keys into that app — the challenge dialog and
  workstation lock still work.
* Three keyboard layouts are supported via `[detection].layout` in the
  config: `iso_uk` (104-key ISO UK, default), `ansi_us` (104-key US
  ANSI), and `iso_uk_122` (122-key ISO UK terminal board). Other
  physical layouts (AZERTY, JIS) work but locality distances on the
  rearranged keys will be slightly off until a matching map is added.
  On a 122-key board the left-side PF cluster has non-standard scan
  codes that vary by firmware and is left unmapped — main-area paw
  landings still trigger detection normally.

## Research

The detection heuristics are derived from the published behaviour of
PawSense (Chris Niswander, Ig Nobel 2000) and several independent
write-ups. Key sources:

* PawSense product page — <http://www.bitboost.com/pawsense/>
* Priceonomics — *The Software That Detects When a Cat Is Messing With Your Keyboard*
  <https://priceonomics.com/the-software-that-detects-when-a-cat-is-messing/>
* Core77 — *PawSense detects, blocks cats from typing on computers*
  <https://www.core77.com/posts/6473/PawSense-detects-blocks-cats-from-typing-on-computers>
* Improbable Research — Ig Nobel coverage and *"Cat Typing" — towards a possible remedy*
  <https://improbable.com/2015/09/14/prize-winning-cat-on-your-keyboard-detector/>
  <https://improbable.com/2018/09/06/cat-typing-towards-a-possible-remedy/>
* Jim Fowler — *Detecting "cat-like" typing*
  <https://kisonecat.com/blog/detecting-cat-like-typing/>
* adryd — *Discord's cat-like typing detection writeup*
  <https://adryd.com/pages/cat-like-typing/>

## Licence

MIT — see [LICENSE](LICENSE).
