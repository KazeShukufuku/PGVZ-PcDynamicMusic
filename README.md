# PcDynamicMusic

## Language

- [English description](README.md)
- [中文说明](README.zh-CN.md)

Dynamic PC-style music mod for [Plant Girls vs Zombies](https://ifdian.net/a/plants).

The mod patches the game's bundled `Lawn.deps.json` and
`Lawn.runtimeconfig.json` to load a .NET startup hook, then uses
RuntimeDetour and BASS to play the original PC `mainmusic.mo3` file. It mirrors
the PvZ-Portable dynamic music rules:

- Enter burst when visible, living enemy zombies on the board are `>= 10`.
- Leave burst when that count drops below `4`.
- Day, pool, fog, and roof use channel-volume mixing in `mainmusic.mo3`.
- Night uses a second stream because Moongrains keeps the drum section at a
  different order range.

## References and Attribution

This mod was created with reference to, and contains implementation details
adapted from:

- wszqkzqk, "PvZ-Portable Music System":
  <https://wszqkzqk.github.io/2026/03/02/PvZ-Portable-Music-System/>
- `wszqkzqk/PvZ-Portable`:
  <https://github.com/wszqkzqk/PvZ-Portable>

The dynamic BGM behavior, MO3 order ranges, track/channel grouping, state
machine timings, and night-music two-stream approach are adapted from the
PvZ-Portable music-system write-up and the related PvZ-Portable source code.

This mod is designed for [Plant Girls vs Zombies](https://ifdian.net/a/plants)
and interoperates with its `Lawn.dll` assembly at build time and through
runtime detours.

See `THIRD_PARTY_NOTICES.md` for attribution details.

## AI Assistance Notice

This mod was developed with assistance from AI tools for code analysis,
implementation, documentation drafting, and debugging. The resulting code and
documentation were reviewed and tested by the maintainer before release.

## Required User Assets

The distributable mod source/package should not include copyrighted PvZ music
or BASS binaries.

Put these files here before installing:

```text
mods/PcDynamicMusic/assets/mainmusic.mo3
mods/PcDynamicMusic/native/bass.dll
```

`mainmusic.mo3` must come from your legally owned PvZ PC copy. `bass.dll` must
come from the official [Un4seen BASS](https://www.un4seen.com/) distribution that matches your platform.
This game build is win-x64, so the 64-bit `bass.dll` is required. A 32-bit
`bass.dll` will be detected and the mod will fall back to the original OGG
music instead of crashing the game.

## Install

From the game root:

```powershell
powershell -ExecutionPolicy Bypass -File .\mods\PcDynamicMusic\install.ps1
```

The installer creates:

```text
PcDynamicMusicMod.dll
mods/PcDynamicMusic/.backup/Lawn.exe.pcdynamicmusic.bak
mods/PcDynamicMusic/.patched/Lawn.deps.json
mods/PcDynamicMusic/.patched/Lawn.runtimeconfig.json
mods/PcDynamicMusic/PcDynamicMusic.ini
```

Logging is off by default. To enable diagnostic logs, edit:

```text
mods/PcDynamicMusic/PcDynamicMusic.ini
```

and set:

```ini
EnableLog=true
```

Logs are written to:

```text
mods/PcDynamicMusic/PcDynamicMusic.log
```

## Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File .\mods\PcDynamicMusic\uninstall.ps1
```

## Notes

If the required assets are missing, the hook returns control to the original
OGG music system and the game should behave like an unmodified build.

## License

The source code for this mod is licensed under the GNU Lesser General Public
License v3.0 or later (`LGPL-3.0-or-later`), matching the license stated by
`wszqkzqk/PvZ-Portable`.

See:

```text
mods/PcDynamicMusic/LICENSE
mods/PcDynamicMusic/COPYING
mods/PcDynamicMusic/THIRD_PARTY_NOTICES.md
```

This license applies to the mod source code in this directory. It does not grant
rights to redistribute PopCap/EA Plants vs. Zombies music, game assets, this
modified game build, or Un4seen BASS binaries. Users must provide
`mainmusic.mo3` from their own legally owned PvZ PC copy and obtain `bass.dll`
under the applicable BASS license from Un4seen.
