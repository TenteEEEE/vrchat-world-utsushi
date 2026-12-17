# Utsushi

Show a Google Sheets range on boards in a VRChat world, and update it **without re-uploading the world**. Built for event teams: staff edit the team's spreadsheet, and the boards in the world follow within a few minutes.

- Keeps the sheet's look: background and text colours, bold/italic/underline/strikethrough, merged cells, column widths, row heights, alignment.
- Columns and text auto-fit by default so cell contents stay inside the board; manual column ratios remain available.
- Visitors do not need "Allow Untrusted URLs".
- No network sync: every client reads the same published JSON, so late joiners see the same thing.

The full step-by-step guide (for non-technical event staff) is in Japanese: **`README.ja.md`**.

Each spreadsheet publishes all enabled ranges through one URL. Set in-world viewing access on each `Utsushi Source` with its PermissionController. If different audiences need different data, use separate spreadsheets and separate Sources/Displays.

## Requirements

- Unity 2022.3, VRChat Worlds SDK 3.10.0 or later (UdonSharp, TextMeshPro)
- A Google account for the spreadsheet, and one GitHub account for the team admin (a dedicated shared account is recommended)

## Install

Add `https://tenteeeee.github.io/vpm-repos/index.json` in VRChat Creator Companion (Settings → Packages → Add Repository), then add **Utsushi** to your project. The prefabs are prebuilt; no build step is needed. The placement menu offers to import TMP Essential Resources if needed.

For manual installation, import the `.unitypackage` from [GitHub Releases](https://github.com/TenteEEEE/vrchat-world-utsushi/releases). Its Apps Script files are under `Assets/Utsushi/AppsScript/`.

After replacing `Utsushi.gs` in an existing spreadsheet, the admin must run **Utsushi → 管理者用 → GitHub連携をやり直す** to reconnect with the same GitHub account; existing Gist URLs remain unchanged. If authorization expires, run **Utsushi → セットアップ・修復**.

## How it works

```
Team spreadsheet ──(bundled Apps Script: on edit / format change / every 5 min if changed, hourly heartbeat)──▶ GitHub Gist ──▶ boards in the world
```

VRChat's String Loading only reads from an allowlist of hosts and Google is not on it, so the Apps Script mirrors the selected ranges as JSON to a GitHub Gist (allowlisted), and the world reads the Gist. String Loading does not follow redirects; use the exact URL the script shows.

## Roles

| Role | Who | Does | GitHub |
| --- | --- | --- | --- |
| Admin | one person on the team | installs the script in the sheet, connects GitHub once, protects the settings tab | account needed |
| World creator | one person | places the boards in Unity, pastes the URL, uploads once | not needed |
| Staff | trusted editors | edit the sheet | not needed |
| Visitors | — | nothing | not needed |

## Setup (short version)

1. **Admin** — install the bundled Apps Script in the spreadsheet, then select the table first and run **Utsushi → セットアップ・修復 (Setup / Repair)**; the selected table is published as the first board. Configure additional ranges in **Utsushi設定 (settings tab)**.
2. **World creator** — run **Tools → TenteEEEE → Utsushi → 掲示板をシーンに置く (Place a board in the scene)**, then paste the board URL into the board's Inspector. The URL is applied and checked automatically.

When formatting is enabled for a range (column E in the settings tab), dropdowns are displayed as chips.

The Japanese guide has the detailed setup steps, menu labels, status messages, and troubleshooting: [README.ja.md](README.ja.md#目次).

The board URL is applied automatically, including right before a build. A build stops only if an active Source has no URL.

Selecting a Source with a board URL in the Inspector accesses that URL once to check the connection when no result is available yet.

The Unity Editor and Apps Script interfaces are Japanese only.

## Privacy and security

- Anyone who has the URL can read published data directly. In-world viewing access limits normal loading and display; it does not keep the data confidential. This matters when a world creator decides to restrict viewing. URLs, Gist history, and downloaded copies cannot be hidden from people who know the URL or revoked.
- Spreadsheet editors can change what is published and can edit the bound script, which runs with the admin's GitHub authorisation. Only trusted people should be editors; protect the settings tab; use a GitHub account dedicated to Utsushi.
- A spreadsheet publishes all enabled ranges through one URL. PermissionController controls viewing inside the world and does not change GitHub access. Keep private information out of published ranges.

- The board URL contains the GitHub username. If sensitive data was published accidentally, remove it from the sheet and delete the Gist to remove its history. A new Gist has a different URL, so the world creator must replace the URL and re-upload the world; copies already obtained cannot be recalled.

## Limits and technical ceilings

To change the board shape, select a Display and use **掲示板のサイズ** (Board size) in its Inspector. Choose landscape, portrait, or square, or enter the width and height in metres. The Canvas and its collider resize together, with Undo and prefab overrides supported. Choose the theme (Light / Dark) in the Inspector. For tall tables, increase the height or split the published range across multiple boards; the whole range fits on one board without scrolling.

Conditional-format colours, borders, images/charts, emoji and font families are not reproduced. Borders are omitted to avoid expanding spreadsheet access permissions; thin grid lines are shown instead. Dropdown chip colours can be read from the source cells when a dropdown uses values from a range and those cells have colours. Otherwise, chips are coloured automatically by name; turn off the Display option for colouring chips by name to disable automatic colours. Dropdowns are displayed as chips regardless of their Sheets display style.

There is no configured maximum number of ranges, rows, columns, cells, or overlays. Large tables take longer to publish and draw, and the text becomes smaller to fit. Pools grow as needed.

A single cell displays up to 4,000 characters. Longer cell text is shortened with an ellipsis. Google Apps Script publishing has a 4 minute 30 second time budget; if it is exceeded, publishing fails and the existing Gist is left unchanged. JSON larger than 10 MB cannot be published. A warning appears when a range contains more than 5,000 visible cells. Free Google accounts have a 90 minute daily trigger runtime quota, so publishing large tables every five minutes may use up that allowance; this has not been measured.

The bundled Noto Sans JP font does not include Hangul, Simplified Chinese, or emoji glyphs, so those characters appear as □.

## Display language

In-world Source and Display messages can use Japanese or English. Auto follows each visitor's VRChat language: Japanese when it starts with `ja`, and English otherwise. A Display always follows its Source. The Editor and Apps Script interfaces are Japanese only.

## Upgrading from 0.x

- The Display fields `maxRows`, `maxCols`, and `maxOverlays` were removed. `maxChips` was removed in 0.3.1, and `refreshBusyText` was removed in 0.2.1.
- Source and Display text fields now override the Japanese and English defaults. Leave a field empty, or set it to its old Japanese default, to use the default for the selected display language.
- When moving from a `.unitypackage` install to VPM, the old `.unitypackage` folder is cleaned up through `legacyFolders`. Do not install the package by both methods.

- Updating the Unity package does not update the script in the spreadsheet. The old menu remains until the new `Utsushi.gs` is pasted into it.
- Old → new names: **はじめにセットアップ** → **セットアップ・修復**; **Install Sample into Current Scene** → **掲示板をシーンに置く**; **URL を適用** was removed because the board URL is applied automatically.
- Check the script version at the end of **状態とURLを表示** (スクリプトの版: X).
- Breaking change: Display `language` was removed; Source `staleMinutes`, `manualCooldown`, and `startDelayMax` are now constants.

## Troubleshooting

- **No URL is set:** Paste the board URL into the board's Inspector.
- **Range not found:** Check the range name in the spreadsheet settings and the Display. An empty Display range name uses the first configured range.
- **Auto-publish has stopped:** Open the Japanese Utsushi menu and check the publishing status and URL. Run **Utsushi → セットアップ・修復** if authorization has expired.
- **□ boxes:** The bundled font lacks some scripts and emoji. Use Japanese or English text supported by Noto Sans JP.

In-world status examples: `Updated 21:05 (just now)`, `Updated 21:05 (2 h ago) · may be out of date`, `Updated 21:05 (3 min ago) · retrying`, `Loading…`, `Come closer to load`, and `Couldn't load · retrying in 10s (timed out)`. Errors can also say `invalid data` or `HTTP 404`.

Other messages include `No range has been published yet`, `No data source is set`, `You don't have permission to view this`, and `Checking permission…`.

## VRChat String Loading

VRChat allows one String Loading request every five seconds across the entire world. Utsushi shares this limit with every other world feature that uses String Loading. Manual refreshes and other requests may wait.

## iOS

VRChat on iPhone may truncate String Loading data above about 800 KB, based on community reports. Utsushi warns when published JSON exceeds this size but continues publishing; smaller ranges are more reliable on iPhone.

The design and the JSON format are specified in `docs/SPEC.md`.

## License

MIT. Bundled font Noto Sans JP is under the SIL Open Font License 1.1 (`Fonts/OFL-1.1.txt`).

## Personal prompter

A hand-held script card that only you can see.

**Sheet.** Publish each script as a range with Scene / Type / Text columns (Japanese headers 場面 / 種別 / 本文 also work). A first row with a Text (本文) header is read as headers even if the range's header box is not ticked. Without a recognized Text header, one column means text, two mean scene and text, and three or more mean scene, type and text. Blank scenes inherit the previous one; rows with empty text are not shown, but their scene and time carry forward to following rows. An empty type or セリフ is a line to read aloud; any other type is shown as an action note with a small tag, and 注意 is highlighted.

Optional Time and Memo columns (headers 時刻 / メモ or Time / Memo / Note) are used when present. The first time in a scene is its planned time, shown next to the scene name and in the index; if you are still on a scene after the next one was due, the bottom bar shows how late you are (for example +3分) before the clock. Memos appear in small type under their line.

**Unity.** Choose **Tools → TenteEEEE → Utsushi → プロンプターをシーンに置く** and set the Source and script ranges on the Handle's inspector (pick from the published list; an empty list offers every published range). Name a single range to lock the prompter to that script, so nobody has to pick it in the world; シーンのボードから追加 adds the range of a board already in the scene. Turn on 初めての人の表示を HUD にする to start players with no saved settings in HUD mode. **プロンプターを作り直す** rebuilds every prompter in the scene and keeps its settings.

**In the world.** Pick a script with ◀ ▶ on the start panel and press 台本を開く; the card appears in front of you. It shows a whole scene at once and splits it into pages only when it does not fit (page count top right, ▼ 続きがあります at the bottom). The bottom bar shows the next scene and the time; a thin line under the header shows progress through the script. 目次 lists the scenes: pick one with the trigger or ▲ ▼ and press 開く (or 閉じる on the scene you are reading, which keeps your page). Holding the trigger shows progress toward going back in the bottom bar. If you leave the grip behind and move more than 4 m away (warp, respawn), it comes back to you. For nine or more pages, the header shows the page number and total instead of dots. Lines that still do not fit at 18 px are clipped to the body, with a footer warning. If a sheet update cannot be reloaded, the previous content stays visible with a footer warning.

Two display modes, switched at any time with 手持ち / HUD next to 表示 on the start panel or in the card's settings (gear). When you are done, press 閉じる on the start panel; your place is kept, so opening the script again continues where you left off.

- **Hand-held.** Hold the card by the grip under it. Released, it floats where it is. Pointing at the text does not change it.
- **HUD.** Fixed in your view and moves with your head; its height, side and distance are adjustable in the settings. The grip becomes a presenter-style remote that fits in one hand: trigger for next, hold to go back. A remote left behind (after a teleport, say) comes straight back in front of you, on the side of the hand that last held it. In VR, push the right stick down for 0.5 s to hide the card for a while (it folds shut as you push and disappears completely; do it again to bring it back). A ring at the card centre shows hold progress.

The gear button at the end of the card's buttons opens a settings panel beside the card: text size and line spacing on the 文字 tab; card size (70–150 %), transparency (0–50 %, text stays solid) and theme (ダーク or ライト, the same colours as boards) on the カード tab; display mode and the HUD's position on the 表示 tab. 台本を閉じる at the bottom of the panel closes the script without going back to the start panel. Changes apply to the text you are reading, and you can keep paging with the panel open to check other pages. Settings are saved per player in the world and come back on your next visit, together with the last script you opened.

| Action | VR | Desktop |
|---|---|---|
| Hold / let go | Grab the grip (it stays in hand); grab again to let go | Click the grip |
| Next (page or scene) | Trigger while holding, or 次へ ▶ | Click while holding, or PageDown |
| Back | Hold the trigger 0.5 s, or ◀ 戻る | PageUp |
| Scene index | 目次, pick, then 開く / 閉じる | Home |
| Bring it back | 手元に呼ぶ on the start panel | same |
| Hand-held ⇄ HUD | 手持ち or HUD on the start panel | same |
| Bring the HUD remote to your hand | Push the right stick up, then squeeze the grip | — |
| Hide / show the HUD | Right stick down for 0.5 s | — |
| Close | 閉じる on the start panel, or 台本を閉じる in the settings panel | same |
| Reading settings | The gear on the card, then the panel beside it (完了 closes it) | same |

Edits to the sheet are applied while you read, staying in place, with a short notice in the bottom bar. The card and its contents are local to you; the published URL itself is not protected by in-world permissions, so do not put secrets in it.
