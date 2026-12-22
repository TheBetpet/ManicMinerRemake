# Manic Miner (Amstrad CPC) – C# / MonoGame remake

Reverse-engineered from the CPC `.dsk` and the two `.sna` snapshots in `Amstrad Source Media/`.

## Projects
- `src/ManicMiner.Remake` – **the game engine used by the player and editor**: C# game state,
  fixed-step updates and an indexed-colour canvas. Graphics, layouts and music are loaded as named
  assets; the game does not load a memory image or address its display as machine memory.
- `src/ManicMiner.Shared` – level data, display helpers and sound synthesis shared by both engines.
- `src/ManicMiner.Core` – archived legacy implementation, excluded from the solution and its tests.
- `src/ManicMiner.Game` – MonoGame (DesktopGL) player. `dotnet run --project src/ManicMiner.Game`.
  Optional: `--level file.json` (test one cavern), `--levels folder` (play a custom campaign).
  Keys: Q/E/T/U/O or ← left; W/R/Y/I/P/[ or → right; Space/bottom row/↑ jump;
  A/S/D/F/G pause or resume (left/right or a start key also resumes); Enter, ], H/J/K/L or ;/' start or
  toggle music; Esc to title.
- `src/ManicMiner.Editor` – cavern editor. Tiles, guardians (drag to move), Willy start, portal,
  palette/name/air/special-handler properties, F5 test-play inside the editor. Levels are saved as JSON in
  `~/Documents/ManicMinerLevels`.  The 20 originals can be edited and are saved as custom copies.
- `verify/ManicMiner.Verify` – headless checks (`dotnet run --project verify/ManicMiner.Verify -- . all|smoke|preview|pack`).
  `preview` writes cavern images to the system temporary directory.
- `Assets/` – extracted data (`sprites.bin`, `tiles.bin`, `levels.json`, …) plus PNG sprite sheets/previews in
  `Assets/Sheets`, `Assets/Previews`. `tools/` holds the Python extractor/disassembler that produced them.
  `music.json` contains title and cavern notes with sound periods and durations in hundredths of a second;
  title notes have separate periods for the two voices.

## Expansion packs
A pack is one `.mmpack` file (JSON: Name, Author, Description, Levels) holding any number of caverns.
- **Editor**: `Ctrl+G` marks/unmarks the current cavern for the pack (`[P]` in the title), `Ctrl+E` asks for a pack
  name and exports the marked caverns (or all custom caverns if none are marked) to `~/Documents/ManicMinerPacks/`.
  `Ctrl+I` imports the next pack found on disk as editable caverns, so a pack can be revised and re-exported.
- **Game**: packs in `~/Documents/ManicMinerPacks/` or a `Packs/` folder beside the game are listed in a
  "Select game" menu at start-up (Up/Down, Enter); `F9` returns to it. `--pack file.mmpack` plays one directly.
  Share a pack by copying the file. Caverns are played in order and loop back to the first after the last.

## Fidelity notes
- The indexed canvas preserves the original palette, sprite appearance and visual effects.
- Custom caverns can contain separated conveyors running in different directions.
- The CPC font is **not** in the supplied media; `font.bin` was taken from a CPC464 ROM image
  (`/usr/share/caprice32/rom/cpc464.rom`). Replace it with your own ROM dump if needed.
- Sound is a synthesised approximation of the AY chip/firmware envelopes, not a register-exact emulation.
- The game-over descent and palette-cycle duration and the level-complete air bonus were timed against
  supplied CPC recordings. Pausing and resuming take effect immediately.
- Special cavern logic has gameplay and visual regression coverage, but not every interaction is covered.
- Keys are latched between the game's keyboard scans so short taps are not lost.
- The archived legacy engine is not used by the game, editor, verifier, or tests.

## Tests

`dotnet test tests/ManicMiner.Tests` runs data, screen, pack, sound, input and gameplay tests, including
frame and audio regression snapshots. Most frames were reference-verified; the late frames for caverns 2 and 6
were updated after fixing jumps at platform edges. Audio snapshots were updated after
correcting tone pitch against the supplied CPC recording. Tests exercise special cavern mechanics, a
constructed 20-cavern campaign, and a continuous playthrough of all 20 original caverns back to the first.
GUI interactions are not covered by automated tests.
