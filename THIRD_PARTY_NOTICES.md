# Third-party notices

This repository contains only the Cyclic Launch Fix plugin's own source code.
No game files, BepInEx binaries, or build output are committed here. Build
output (`bin/`, `obj/`) is gitignored.

The published Steam Workshop item contains the plugin DLL, its preview image
and this documentation. BepInEx is **not** bundled; users install BepInEx 5
themselves.

The plugin is compiled against the following projects:

## BepInEx 5.4.23.6 — LGPL-2.1

- Project: https://github.com/BepInEx/BepInEx
- License: GNU Lesser General Public License v2.1
- License text: https://github.com/BepInEx/BepInEx/blob/master/LICENSE

BepInEx is loaded by the game at runtime and is not redistributed here.

## HarmonyX / 0Harmony — MIT

- Project: https://github.com/BepInEx/HarmonyX
- License: MIT

## MonoMod — MIT

- Project: https://github.com/MonoMod/MonoMod
- License: MIT

## Mono.Cecil — MIT

- Project: https://github.com/jbevain/cecil
- License: MIT

## UnityEngine

The plugin references Unity assemblies and the game's own `Assembly-CSharp.dll`
from the local Solar Expanse installation at build time. They are not committed
or redistributed.

---

This is an unofficial, AI-generated fan mod. Solar Expanse and its assets belong
to SpaceOps.
