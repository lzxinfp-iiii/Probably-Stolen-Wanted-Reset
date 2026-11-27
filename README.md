# Probably Stolen — Wanted Character Reset

A mod for [Probably Stolen](https://store.steampowered.com/app/4348910/) (深空当铺：可能是偷的) that resets any wanted character's **entire storyline state** — special dates, visit schedules, event queues, phone states, static flags — back to its **initial state**, per character, on demand.

**Not reverted:** rewards already collected (cash), faction/security reputation changes.

> **Notice** — Developed with technical support from DSH and DeepSeek-V4-Pro. All included characters have been manually verified on game version 0.46D (latest as of 2026-11-28) to reset and reappear correctly; later storyline behavior, however, is not guaranteed to be completely unaffected. Report issues on the GitHub repository, or leave a comment on the Workshop.

## Features

- **Automatic save backup before every reset**: the current save is copied into a new, timestamped save slot (visible and loadable in the load menu); if the backup fails, the reset is cancelled
- **Per-character reset** for 15 characters (the nine wanted criminals, Serpico, Eleanor, Officer Lun, the Blackmailer, the Aug and Georgio), or all at once (with a confirm step)
- **In-game panel** on `F7` (press again to close; rebindable in Settings → Keys or via the panel's bottom-right button), no dev tools required
- **Visit tracking**: the mod records who was queued at shutter-open and who actually reached the counter, so the status column distinguishes *never appeared / came but not met / met but not reported / reported / arrested / dead / concluded*
- **Fully bilingual UI**: a language button next to "About" switches the whole panel (title, buttons, statuses, notes) between Chinese and English
- Console command `wanted-reset <id>` and F9 debug buttons (both need a `dev.txt` next to the game executable)
- Resets, per character: wanted poster status, random spawn pool, visit trackers, queued client visits, queued & active events, all saved storyline fields, phone states, static flags, storyline anchors
- Uses only the official modding API (no Harmony patches) — declares **no capabilities**

## Install

1. Copy the mod folder so it ends up as `...\Probably Stolen\Mods\wanted_reset\` containing `manifest.xml` and `WantedReset.dll`.
   - Steam default: `C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Mods\`
2. Launch the game → **Mods** menu → activate **通缉人物状态重置 / Wanted Character Reset** → **restart the game**.
   - Activation notes that the mod declares the **files** capability (used only to copy the save as a backup before each reset).

## Usage

| Way | How |
|---|---|
| **F7 panel** (recommended) | Load a save, enter the store, press F7 to open (press again or Esc to close). The reset page is a three-column table: reset button / name / status; resetting does not close the window. Bottom-left shows today's wanted visitors; bottom-right rebinds the hotkey. |
| Console command | Create an empty `dev.txt` next to `Probably Stolen.exe`, restart, press F8: `wanted-reset wanted2`, `wanted-reset serpico`, `wanted-reset all` |
| F9 dev menu | Needs `dev.txt`: F9 → Command → "打开通缉人物状态重置面板" / "重置全部通缉角色剧情" |

### Character statuses

The third column shows one of (mod-tracked, refreshed by the top "Refresh" button):

| Status | Meaning |
|---|---|
| 未出现 / Never appeared | Never queued nor met in this run (storyline not started) |
| 来过但未遇见 / Came, not met | Was queued on some day but the shop closed before they were served |
| 未举报 / Not reported | Met, poster still open |
| 已举报/抓获 / Reported/Captured | Poster closed (the game merges report/capture/shot into "case closed") |
| 已被捕(擒) / Arrested(Captured) | Storyline arrest (Eleanor, Officer Lun, Lou captured) |
| 已死亡 / Dead | Eleanor's death flag; Serpico inferred from the missed feeding deadline |
| 已了结 / Concluded | Storyline finished (Lou, Serpico conclusion, Eleanor conclusion) |
| 未知 / Unknown | Pre-mod save history that cannot be reconstructed (clears once they queue again) |

## Supported characters

| id | Character | What is reset |
|---|---|---|
| `wanted1` | James Bailey | met day; poster; spawn pool (14-day return cycle usable again) |
| `wanted2` | The Butcher | met/arrested days, report warning, vandalism/cleaver/hunt line (incl. Sawyer's offer), poster, pool |
| `wanted3` | Arthur Lafleur | poster, pool, cancels the queued "Arthur captured" event |
| `wanted4` | Odin | odin budget (350), revolution merchant phone back to initial (unreachable), poster, queued visits; **re-queues Odin's intro for the next day** (vanilla intro is hard-coded to day 2/10) |
| `wanted5` | Lou | all 30+ Lou-line fields (first visit, arrest, shot, operative, locker, bomb, disguise, demand…), cancels "admiral assassinated" & "warehouse shootout" events, static flag, poster |
| `wanted6` | Li Beiwen | next-visit schedule (liNextVisit/liNextVisitDay), poster, pool |
| `wanted7` | Juan | met/plea flags, poster, pool |
| `wanted8` | John Smith | met/reported days, return queue, vandalism flags, poster, pool |
| `wanted9` | Leroy (corrupt inspector) | poster, pool (no saved fields) |
| `serpico` | Serpico | calls the game's own `SerpicoStoryline.ResetProgress()` (report/letter/food/document choice/posters) + test-mode flag + storyline re-anchored a few days out |
| `eleanor` | Eleanor | all 22 Eleanor-line fields (fund, arrest, bail, uncle reported, warning, plan, drive, conclusion…), cancels the "info leaked" event, clears the death flag, re-anchored |
| `lun` | Officer Lun | addiction level, arrested flag, re-anchored |
| `blackmailer` | Blackmailer | re-arms the "blackmail" perk (when the storyline was involved), visits every 7 days (day % 7 == 1) again |
| `aug` | Aug | re-arms the Aug storyline immediately (threat back to 15); see "Aug threat mechanics" below. **The status column shows the current threat value live** |
| `georgio` | Georgio | loan / nuclear-waste flags reset, storyline re-anchored, replays from the first act |
| `all` | Everything | runs all of the above |

### Aug threat mechanics

- Threat starts at 15; aug customers arrive roughly every 6–8 days and must be identified and dealt with at the counter;
- **Report or shoot one → threat drops; let one leave → threat rises**;
- At 0 threat, 50 days after the intro, security closes the case;
- At 100 threat:

| Difficulty | Game over at 100 | Deal with one | Let one leave |
|---|---|---|---|
| Cozy | No | −25 | +10 |
| Normal | No | −25 | +10 |
| Hard | **Yes** | −10 | +15 |
| Challenge | **Yes** | −8 | +16 |

- Exception: with the "Aug Menace" starting perk, 100 threat always ends the run regardless of difficulty, and security never closes the case.

## How it works / limitations

- The reset is an **in-memory operation**: pass at least one in-game save cycle (sleep / close the day) so it is written to the save file. Quitting immediately may lose it.
- **Automatic backup**: every reset first copies the current save into a new timestamped slot (visible in the load menu); a failed backup cancels the reset. The backup reflects the latest on-disk save point.
- Random wanted spawns follow the vanilla pacing after a reset (day 5/14 gate, 4% +2%/day, guaranteed after 16 days).
- Serpico / Eleanor / Officer Lun storylines are re-anchored with the game's built-in `StorylineSchedule.DebugReanchor`, so they replay from their first act a few days later (storylines are kept ≥ 4 days apart).
- Odin's vanilla intro is hard-coded to day 2 / 10; the mod re-queues his intro for the next day instead.
- Physical items already in the store (e.g. Lou's toy-box bomb) are not removed — only the storyline flags are cleared.
- Eleanor's death flag is cleared (she is "resurrected") when her arc is reset.
- Collected rewards and reputation changes are intentionally **not** rolled back.
- Every reset auto-backs up the current save into a new timestamped slot (loadable from the load menu), so no manual backup is needed.

## Changelog

### v1.1 (current) — new in this version

- **3 new resettable characters** (12 → 15): the Blackmailer (perk-driven, weekly), the Aug (threat-mechanic enemy, re-armed on reset) and Georgio (full storyline, re-anchored and replayed on reset);
- **New: automatic save backup before every reset** — the current save is copied into a new timestamped slot (loadable from the load menu), "reset all" backs up once, a failed backup cancels the reset, success shows a brief toast; declares the `files` capability;
- **New: reset-all confirmation dialog**;
- **New: live Aug threat value** in the status column;
- **New: full Aug threat-mechanics explanation** on the "Arrival logic" page (bilingual);
- Other: Officer Lun renamed; pager "Reset" → "Reset panel"; the name column is plain text; removed the refresh toast and the "open repository" button.

### v1.0 (published Workshop version, baseline)

12 characters, F7 three-column panel, 8-state status column, bilingual UI, rebindable hotkey, console command.

## Build

Requirements: the game installed, [.NET SDK](https://dotnet.microsoft.com/download) 6.0 or later.

```powershell
# Build (auto-detects the default Steam path; override with -GameDir)
.\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Probably Stolen"

# Build and install straight into the game's Mods folder
.\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Probably Stolen" -Install
```

Or build directly:

```bash
dotnet build WantedReset.csproj -c Release -p:ProbablyStolenDir="D:\...\Probably Stolen"
```

## License

[MIT](LICENSE) © 2026 lzxinfp-iiii — covers only this mod's original code. No game code or assets are redistributed; the game's DLLs are compile-time references only.

Built with the official modding API documented at [dragonpan2/probably-stolen-modding](https://github.com/dragonpan2/probably-stolen-modding).

**Developing / modifying this mod?** Start with [AGENTS.md](AGENTS.md) — a complete walkthrough of the project layout, the game APIs used, and step-by-step recipes for common changes.
