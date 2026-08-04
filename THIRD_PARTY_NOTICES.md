# Third-Party Notices

## Plant Girls vs Zombies

This mod is designed for Plant Girls vs Zombies and interoperates with its
`Lawn.dll` assembly at build time. The installer patches the game's bundled
`Lawn.deps.json` and `Lawn.runtimeconfig.json` so the mod can load through a
.NET startup hook; at runtime the mod uses detours for music, board update,
pause, and volume paths.

Project/home page:

- <https://ifdian.net/a/plants>

This mod does not include Plant Girls vs Zombies binaries, source code, assets,
or modified game files. Users must provide their own copy of the game.

## PvZ-Portable

This mod contains code and implementation details adapted from the dynamic music
system in `wszqkzqk/PvZ-Portable`, especially:

- `src/Lawn/System/Music.cpp`
- `src/Lawn/System/Music.h`

Adapted elements include the dynamic BGM state machine, zombie-count thresholds,
MO3 order ranges, drum/hihat channel grouping, and the night music two-stream
approach.

Upstream project:

- <https://github.com/wszqkzqk/PvZ-Portable>
- <https://wszqkzqk.github.io/2026/03/02/PvZ-Portable-Music-System/>

PvZ-Portable copyright notice:

```text
Copyright (C) 2026 Zhou Qiankang <wszqkzqk@qq.com>
SPDX-License-Identifier: LGPL-3.0-or-later
```

The relevant upstream code is licensed under the GNU Lesser General Public
License v3.0 or later. This mod is therefore also distributed under
`LGPL-3.0-or-later`. See `LICENSE` and `COPYING`.

## Plants vs. Zombies Assets

This mod does not grant rights to redistribute PopCap/EA Plants vs. Zombies
music, game assets, or game binaries. Users must provide `mainmusic.mo3` from
their own legally owned PvZ PC copy.

## Un4seen BASS

This mod uses BASS at runtime through dynamic loading. BASS is developed by
Un4seen Developments and is subject to its own license:

- <https://www.un4seen.com/>

Release packages for this mod should not include BASS binaries unless the
distributor has verified that the intended distribution complies with the
applicable BASS license.
