# Changelog

## [0.7.0-beta.5] - 2026-12-17

### Added
- Prompter HUD: in VR, push the right stick up to bring the remote to your right hand for pickup.
- Prompter HUD: a ring shows right-stick hold progress when hiding or showing the card.

### Fixed
- Prompter HUD: the card now disappears completely when hidden, without leaving a thin line.

## [0.7.0-beta.4] - 2026-12-17

### Fixed

- Prompter: failed reloads keep the previous script and show a warning; failed selections keep the current script. Reloads preserve the current scene and index selection where possible.
- Prompter: long lines are clipped to the body with a warning; sheet text displays literal markup. Correct header fallback, hidden HUD state, remote return, pickup visibility and station selection.
- Prompter: the hold indicator clears on release or drop; reloads avoid duplicate renders and repeated script preference writes.

### Changed

- Prompter: cache line measurements for paging, and show a page counter instead of dots beyond eight pages. Proximity reporting uses the station while idle.

## [0.7.0-beta.3] - 2026-12-17

### Added

- Prompter HUD: a remote left behind (teleport, respawn, walking off more than 1.2 m) comes straight back in front of the reader, on the side of the hand that last held it.
- Prompter HUD: in VR, holding the right stick down for 0.5 s hides the card, and again shows it. The card folds shut (or open) while the stick is held and springs back if it is let go early; the remote shows 非表示中 while the card is hidden.

## [0.7.0-beta.2] - 2026-12-16

### Fixed

- Prompter: the hover highlight on the grip no longer breaks into blue streaks. The grip's invisible outline is now a thin box of the grip's size instead of a flat plate.

## [0.7.0-beta.1] - 2026-12-16

### Changed

- Prompter rebuilt as a hand-held script card: hold it by the grip (VRCPickup), trigger for next, hold 0.5 s to go back, and it floats where you let go. 戻る / 次へ buttons under the card. The display and the grip label are separate objects that follow the grip, so hovering no longer hides any text; the grip carries an invisible thin box of its size so the hover outline traces the grip (or remote) instead of a grey box covering it.
- The card shows a whole scene at once and splits it into pages only when it does not fit; next moves to the next page, then the next scene. Smaller text.
- Scripts use Scene / Type / Text columns (by header name, or by position). A first row naming the Text column is a header even when the range's header box is not ticked. Blank scenes inherit the previous one; non-line types are tagged and coloured.
- Sheet edits apply while reading and keep the current line.
- An empty range list offers every published range; the start panel picks the script, the Inspector picks range names from the published list.

### Added

- Scene index (目次) on the card: trigger or ▲ ▼ to pick, 開く to jump (閉じる on the current scene keeps the page); Home on desktop.
- Hold-to-go-back progress in the footer while the trigger is held.
- Clock, script progress line, notices for live reloads and the end of the script; the card returns to you when left more than 4 m behind.
- HUD mode: the same display is fixed in the view (no trailing) and the grip becomes a presenter-style remote; pick 手持ち / HUD on the start panel, or start in it with `startInHud`.
- Start panel: 閉じる appears only while a script is open; the status line shows the current scene. Notices are coloured, and pressing past the first or last page says so.
- Reader settings in a panel beside the card (設定), so the text stays visible while it is adjusted, in three tabs: 文字 (text size with a step scale, line spacing), カード (card size, transparency of the surfaces, theme ダーク / ライト as on boards) and 表示 (hand-held or HUD, and the HUD's height, side and distance). Saved per player with PlayerData along with the last opened script. Paging works with the panel open; 台本を閉じる closes the script from the card.
- New visual design: rounded card, buttons and handle; page dots; footer divider that fills while the trigger is held; rounded selection in the index; a start panel without the product name. The card is depth-tested like boards, so it no longer shows through walls. The handle scales with the card. Settings moved to a small gear button at the end of the button row. Boards share the rounded shape: the 更新 button is rounded and the status dot is a circle. The prompter uses the boards' font and materials, so it adds no font data.
- Optional 時刻 / メモ columns: planned time per scene, lateness against the next scene in the footer, memos under lines.
- A single range locks the prompter to that script (no selector); the inspector can add ranges from boards in the scene.
- Menu "プロンプターを作り直す" rebuilds prompters in the scene, keeping Source and ranges.
- `UtsushiSource.GetRangeNames()` returns the published range names in sheet order.

### Removed

- Old head-locked reader, single-line paging mode, per-line cursor and scene-jump buttons, floating control panel, grip shortcuts, Home / End and F7–F9 keys.

## [0.6.2] - 2026-11-12

### Removed

- Remove the board status suffix shown for large tables (・表が大きく文字が小さくなっています / · table is too large to read comfortably).
- Remove the spreadsheet notice for ranges over 5,000 cells.

## [0.6.1] - 2026-11-12

### Changed

- 「掲示板をシーンに置く」 places the board center 1.3 m above the world origin with a fixed rotation (readable from the -Z side), instead of at the Scene view pivot and camera yaw. Additional boards are placed beside it along +X.
- Rename the Source viewing-access options to match PermissionController: 全員 / 管理者と協力者 / 管理者のみ.

## [0.6.0] - 2026-11-12

### Changed

- Publish the package as `com.tentee.vrc-utsushi` from `TenteEEEE/vrchat-world-utsushi`.

All notable changes to this package are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the package uses [Semantic Versioning](https://semver.org/).

## [0.5.0] - 2026-11-12

### Added

- Add Display Inspector controls for board width and height, landscape/portrait/square presets, and world size in metres. Resizing updates the Canvas and collider together and supports Undo and prefab overrides.
- Add the script version to the Apps Script status dialog.
- Edit several boards or data sources at once in the Inspector.
- Warn in the Apps Script before publishing an empty board, and stop automatic publishing that would empty all boards.
- Expose `GetStatusLevel()` value `3` for the preparing state.

### Changed

- Apply the board URL automatically when it is edited and right before a build; remove the "URL を適用" button.
- Check the connection automatically and show the result in plain language; keep the range list across script reloads.
- Edit the board URL from the Display Inspector; rename user-facing labels to 掲示板URL / データ元 / 表示する範囲.
- Choose the theme (Light / Dark) from the Display Inspector.
- Rename the install menu to "掲示板をシーンに置く", place the board in front of the Scene view, and offer to import TMP Essential Resources.
- Rename the Apps Script menu item to "セットアップ・修復" and route every recovery message to it.
- Publish the table selected when setup starts as the first board.
- Show loading and permission-checking states with the busy colour instead of the error colour.
- A Display always follows its Source language.
- Update status wording, show a warning for large tables, and use the fixed Gist description `Sheet Board`.

### Fixed

- Locate package assets regardless of package installation path.
- Preserve published ranges when repairing after the settings tab is renamed.
- Show disconnected status after GitHub is unlinked rather than reporting normal operation.
- Show an error colour when a requested range is missing.
- Show retry status correctly in proximity mode.
- Prevent text from overflowing dropdown chips.

### Removed

- **Breaking:** Remove Display `language` and replace Source public fields `staleMinutes`, `manualCooldown`, and `startDelayMax` with constants.
- Remove the "直近のエラー" section from the status dialog; the status block already shows it.

## [0.4.0] - 2026-11-09

### Added

- Add automatic Japanese or English in-world messages, following each visitor's VRChat language by default.
- Warn when a published range exceeds 5,000 visible cells or JSON exceeds about 800 KB for iPhone compatibility.
- Add build checks for active Sources with missing or unapplied URLs, and warn when a Display has no Source.

### Changed

- Remove configured limits on range count, table rows and columns, and overlay count. Display pools now grow as needed.
- Exclude manually hidden rows and columns from published output; also exclude filtered rows when the sheet has a filter.
- Enforce a 4 minute 30 second publishing budget, a 10 MB JSON ceiling, and an 8 KB UTF-8 limit for saved state values. Publishing over the time or JSON limit fails visibly and leaves the existing Gist unchanged.
- Use text fields as overrides: blank fields and values matching their old Japanese defaults use the selected language's default text. Display up to 4,000 characters per cell and split column text into row-block segments.

### Removed

- Remove the Display fields `maxRows`, `maxCols`, and `maxOverlays`.

### Fixed

- Keep wrapping and merged-cell rendering when overlays are used; empty cells no longer consume overlays.
- Stop rendering the literal eight-character `</alpha>` closing tag as transparent text.
- Apply hidden-row and filter removal before building the complete range output instead of truncating to 100 rows first.

## [0.3.1] - 2026-11-08

### Fixed

- Draw every dropdown chip. The chip pool stopped at 64, so later dropdown cells in larger ranges were shown as plain text.

### Changed

- Size the chip and arrow pools from `maxRows` × `maxCols`, still creating objects only when needed; removed Display `maxChips`.

## [0.3.0] - 2026-11-05

### Added

- Draw dropdown chips and arrows in the Display.
- Add the `chip` layer to published JSON.
- Use source cell colours for dropdowns that use values from a range.
- Add automatic chip colours by name, enabled by default with `chipAutoPalette`.
- Add Display fields `maxChips`, `chipColor`, `chipArrowColor`, `chipAutoPalette`, `chipPalette`, `chipTemplate`, and `arrowTemplate`.

### Changed

- Make bold text heavier with TMP material `_WeightBold` set to 1.25.
- Correct vertical centring for cells whose font size differs from the base size and for columns whose first row is larger.

## [0.2.1] - 2026-11-04

### Changed

- Kept the refresh button label unchanged while fetching and indicated its disabled state with disabled colours; removed Display `refreshBusyText`.
- Reduced the default manual refresh cooldown from 30 seconds to 5 seconds, matching VRChat String Loading's limit of one request per five seconds.
- Updated the default refresh button and status lamp colours for readable contrast in both themes.

## [0.2.0] - 2026-11-04

### Changed

- Displays automatically fit column widths and text to the table area so headings and cells are no longer clipped; manual column ratios are still supported and keep their ratios while text shrinks to fit.
- The new Display option `autoFitColumns` (**列幅を自動調整**) is on by default, so existing boards re-layout after upgrading. Turn it off on a Display to keep the previous column widths.

## [0.1.1] - 2026-11-04

### Added

- JSON now includes the configured range order, so Displays with an empty range name use the first configured range. All-default `style`, `color`, `bg`, `ha`, and `wrap` layers may be omitted; `size` remains present.
- Per-range status is shown in settings column H, with overall publishing status in column J.
- The spreadsheet menu includes **選択範囲を掲示板に追加**, and administrator actions are grouped under **管理者用**.
- Boards show an updating state (status-line suffix, blinking lamp, disabled "更新中…" button) during manual and automatic refreshes, and the refresh button stays disabled during the manual cooldown.
- Device Flow refresh credentials are checked on the five-minute timer, and the administrator is guided through reconnection when authorization expires.

### Changed

- Each spreadsheet publishes all configured ranges through one URL. Viewing access is configured per `SheetBoard Source`; different datasets use separate spreadsheets.
- When a new administrator connects GitHub on a sheet published by someone else, the connection is reported as successful and points to **管理者用 → 公開先を作り直す** (which creates a new URL).
- Dialogs and errors provide plain language, copy buttons, and next steps; failure emails include resolution steps.
- Setup, publishing, and status messages use consistent wording and distinguish an immediate publish from a queued automatic publish. Update times are described as "数分以内" for automatic publishing and "1〜2分" after "今すぐ公開".
- Permission is checked on the one-second Source loop and at fetch/callback boundaries, reducing repeated work when multiple Displays read one Source.
- All Source and Display wording fields are available in their Inspectors.

### Fixed

- A timed-out URL is retired for twice the request timeout. If every URL is retired, the Source waits for the earliest expiry and clears the pending manual-refresh state instead of remaining stuck.
- The former administrator's timer no longer updates shared publishing state or sends failure mail after ownership transfers.
- Failed and expired Device Flow attempts give the correct next step for setup and handoff.
- Administrator handoff installs automatic publishing triggers after the new destination is published; missing GitHub authorization opens the connection dialog.

## [0.1.0] - 2026-11-02

### Fixed

- The former administrator's timer no longer updates shared publishing state or sends failure mail after ownership transfers.
- Failed and expired Device Flow attempts give the correct next step for setup and handoff.
- Administrator handoff installs automatic publishing triggers after the new destination is published; missing GitHub authorization opens the connection dialog.
- UnityPackage exports include both compiled Udon programs and clear dynamic font data, including glyphs populated by previews.
- Reordering configured ranges changes the revision so displays with an empty range name switch to the new first range.

### Added

- Google Sheets → Apps Script → GitHub Gist → String Loading pipeline: boards update without re-uploading the world, and visitors need no "Allow Untrusted URLs".
- Sheet-faithful rendering: background and text colours, bold/italic/underline/strikethrough, font sizes, merged cells, column widths, row heights, per-cell alignment, text overflow into empty neighbours, wrapping, checkboxes, hidden rows and columns skipped.
- Light (sheet-like) and dark board prefabs, grid lines, text scale.
- Apps Script setup wizard with GitHub Device Flow (classic token fallback); publishes on edit, on format change and every 5 minutes when the content changed, plus an hourly heartbeat so boards can tell "no edits" from "publisher stopped"; daily failure mail with the sheet name and URL.
- Settings rows starting with `#` are ignored, so the example row is not published before the range is chosen.
- Editor: URL apply with cache-busting variants, connection check (allowlist, redirects, pinned gist revisions, JSON format), range-name picker, Install Sample.
