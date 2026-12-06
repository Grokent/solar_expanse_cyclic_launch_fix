<p align="center">
  <img src="SolarExpanse.CyclicLaunchFix.png" alt="Cyclic Launch Fix — retro-futurist poster" width="512">
</p>

# Cyclic Launch Fix

A BepInEx 5 / Harmony mod for **Solar Expanse** that fixes the cyclical-mission
payload check that disables the Next button when more than one resource is
selected.

## The bug

In `Game.UI.Windows.Elements.PlanMissionElements.PMMissionParameter.CheckLV`, a
cyclical mission that plans more cargo than the selected launch vehicle can lift
runs this vanilla "auto-fit" logic:

```csharp
cargoAll.listCargo[0].cargoMass =
    Math.Min(lvMaxPayload * lvCount, spacecraftCargoCapacity);
```

Only `listCargo[0]` is changed. Any other resource/module rows keep their full
planned mass, and `CargoAll.CargoCurrent` sums *all* rows. The total therefore
still exceeds the LV capacity, `CheckLV` returns false, and the tooltip reports
"cannot lift this payload".

This is why one resource + Falcon works, two resources + Falcon fails, and Eagle
works (800 t is above the planned total).

## The fix

A Harmony transpiler replaces the `Cargo.set_cargoMass` call inside `CheckLV`
with `CargoMassDistributor.SetDistributedMass`. It:

1. Sums fixed-weight cargo (space modules, crew, fuel/life-support special
   cargo) across all three cargo lists.
2. Sums all resource rows.
3. If the resources do not fit the remaining LV capacity, scales **every**
   resource row proportionally so the total fits, leaving fixed cargo untouched.
4. Leaves a 0.001 t margin for floating-point equality.

The rest of `CheckLV` runs normally, so genuinely overloaded plans still fail.

## Requirements

- Solar Expanse (Steam).
- **BepInEx 5** — Windows x64 build. Tested with **5.4.23.6**; 5.4.23.2 or
  newer should work.
- **Not compatible with BepInEx 6 / Bleeding Edge.** BepInEx 6 uses a different
  loader and API; these DLLs are BepInEx 5 plugins.

## Install

### Windows

1. Close the game.
2. Download `BepInEx_win_x64_5.4.23.6.zip` from the BepInEx 5 releases page.
3. Extract the **contents** into the Solar Expanse folder, next to
   `Solar Expanse.exe`. Steam: right-click Solar Expanse → Manage → Browse
   local files. You should see `winhttp.dll`, `doorstop_config.ini`, and
   `BepInEx/` in the game root.
4. Start the game once, then quit. This creates `BepInEx/LogOutput.log`.
5. Subscribe to this mod on Steam Workshop, or manually copy the
   `CyclicLaunchFix/` folder into `BepInEx/plugins/`.
6. Start the game and check `BepInEx/LogOutput.log` for the mod load line.

### Linux / Steam Deck (Proton)

The game is a Windows Unity build, so use the **Windows x64** BepInEx 5 build
even on Linux/Steam Deck. Proton also needs a DLL override so it loads
BepInEx's `winhttp.dll`.

1. Close the game.
2. Find the game folder:
   - Native Steam / Steam Deck:
     `~/.local/share/Steam/steamapps/common/Solar Expanse/`
   - Flatpak Steam:
     `~/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/Solar Expanse/`
   - Or Steam → right-click Solar Expanse → Manage → Browse local files.
3. Extract `BepInEx_win_x64_5.4.23.6.zip` **contents** into that folder, next
   to `Solar Expanse.exe`.
4. In Steam, right-click Solar Expanse → Properties → Launch Options, and set
   exactly:

   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```

   On Steam Deck Game Mode: select the game → gear icon → Properties →
   Launch Options.
5. Start the game once, then quit.
6. Subscribe to this mod on Steam Workshop, or manually copy the
   `CyclicLaunchFix/` folder into `BepInEx/plugins/`.
7. Start the game and check `BepInEx/LogOutput.log`.

#### Copy-paste install (optional)

> **Security warning:** These are convenience snippets. Read them before
> running, and never run shell commands from people or sites you do not trust.
> The launch-option script edits Steam's `localconfig.vdf` (it creates a
> timestamped backup). Close Solar Expanse first. The manual steps above are
> equally valid.

**Install BepInEx 5 automatically**

```bash
set -euo pipefail
GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/Solar Expanse}"
URL="https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip"
ZIP="${TMPDIR:-/tmp}/BepInEx_win_x64_5.4.23.6.zip"

test -d "$GAME_DIR" || { echo "Game folder not found: $GAME_DIR"; exit 1; }

if command -v curl >/dev/null 2>&1; then
  curl -fL --retry 2 -o "$ZIP" "$URL"
else
  wget -O "$ZIP" "$URL"
fi

echo "6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755  $ZIP" | sha256sum -c -

if command -v unzip >/dev/null 2>&1; then
  unzip -qo "$ZIP" -d "$GAME_DIR"
else
  python3 -m zipfile -e "$ZIP" "$GAME_DIR"
fi

test -f "$GAME_DIR/winhttp.dll"
test -f "$GAME_DIR/BepInEx/core/BepInEx.Preloader.dll"
echo "BepInEx 5.4.23.6 installed in: $GAME_DIR"
```

For Flatpak Steam, replace the first `GAME_DIR=` line with:

```bash
GAME_DIR="$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/Solar Expanse"
```

If you already have BepInEx 6 / Bleeding Edge installed, remove it first; this
snippet installs BepInEx 5 and does not convert or clean up a BepInEx 6 tree.

**Set the Proton launch option automatically**

Close Solar Expanse first. Run this in Desktop Mode. It stops Steam,
sets the launch option for app `1369700`, and starts Steam again:

```bash
# Close the game first. Graceful Steam shutdown:
steam -shutdown 2>/dev/null || true
for i in $(seq 1 30); do pgrep -x steam >/dev/null || break; sleep 1; done

# If Steam is still running, close it manually. As a last resort (may
# interrupt downloads or a running game):
# pkill -TERM -x steam

# Flatpak Steam users: uncomment the next line.
# export STEAM_USERDATA="$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam/userdata"

python3 - <<'PY'
import glob, os, shutil, time

root = os.path.expanduser(os.environ.get(
    "STEAM_USERDATA", "~/.local/share/Steam/userdata"))
value = 'WINEDLLOVERRIDES="winhttp=n,b" %command%'
escaped = value.replace('\\', '\\\\').replace('"', '\\"')

def brace_delta(line):
    depth = 0
    in_quote = False
    escaped_char = False
    for ch in line:
        if escaped_char:
            escaped_char = False
            continue
        if ch == '\\':
            escaped_char = True
            continue
        if ch == '"':
            in_quote = not in_quote
            continue
        if not in_quote:
            if ch == '{':
                depth += 1
            elif ch == '}':
                depth -= 1
    return depth

def edit(path):
    with open(path, 'r', encoding='utf-8', newline='') as handle:
        lines = handle.readlines()
    eol = '\r\n' if lines and lines[0].endswith('\r\n') else '\n'
    changed = False
    i = 0
    while i < len(lines):
        if lines[i].strip() == '"1369700"':
            j = i + 1
            while j < len(lines) and not lines[j].strip():
                j += 1
            if j < len(lines) and lines[j].strip() == '{':
                depth = 0
                k = j
                while k < len(lines):
                    depth += brace_delta(lines[k])
                    if depth == 0 and k > j:
                        break
                    k += 1

                found = None
                indent = '\t\t\t\t\t'
                d = 1
                x = j + 1
                while x < k:
                    if d == 1 and lines[x].strip().startswith('"LaunchOptions"'):
                        found = x
                        break
                    if d == 1 and lines[x].strip().startswith('"'):
                        indent = lines[x][:len(lines[x]) - len(lines[x].lstrip())]
                    d += brace_delta(lines[x])
                    x += 1

                newline = indent + '"LaunchOptions"\t\t"' + escaped + '"' + eol
                if found is not None:
                    if lines[found] != newline:
                        lines[found] = newline
                        changed = True
                else:
                    lines.insert(k, newline)
                    changed = True
                    k += 1
                i = k
        i += 1

    if changed:
        backup = path + '.bak-' + time.strftime('%Y%m%d-%H%M%S')
        shutil.copy2(path, backup)
        tmp = path + '.tmp'
        with open(tmp, 'w', encoding='utf-8', newline='') as handle:
            handle.writelines(lines)
        os.replace(tmp, path)
        print('Updated', path)
        print('Backup ', backup)
    else:
        print('Already set or app block not found:', path)

for path in glob.glob(os.path.join(root, '*', 'config', 'localconfig.vdf')):
    edit(path)
PY

# Desktop Mode: start Steam again.
steam >/dev/null 2>&1 &
```

Verify the value with:

```bash
grep -h '"LaunchOptions".*winhttp' "$HOME/.local/share/Steam/userdata"/*/config/localconfig.vdf
```

If mods do not load, confirm `winhttp.dll`, `doorstop_config.ini` and
`BepInEx/` are in the game root, confirm the launch option is spelled exactly,
and remove any BepInEx 6 / Bleeding Edge installation.

## Build

Requires the .NET SDK (net472 targeting pack is restored via NuGet) and a Solar
Expanse install with BepInEx 5.

```bash
./build.sh
# or
dotnet build -c Release -p:Deploy=true
```

The build copies `SolarExpanse.CyclicLaunchFix.dll`, this README and the
Workshop preview to:

```
<game>/BepInEx/plugins/CyclicLaunchFix/
```

## Steam Workshop

The game's built-in uploader uses the plugin folder as the Workshop content and
looks for a preview named after the DLL:

```
SolarExpanse.CyclicLaunchFix.png
```

Upload from the in-game console (recommended, sets tags):

```
SendToWorkshop jason.solarexpanse.cycliclaunchfix "BepInEx;Fixes"
```

Or use the in-game **Mods** menu, select the mod, set/confirm the title and
description, and upload. For later updates, pass the Workshop ID:

```
SendToWorkshop jason.solarexpanse.cycliclaunchfix "BepInEx;Fixes" <workshopId>
```

Required Workshop tags: **BepInEx** and **Fixes**.

> **Close the console before clicking any dialog.** While the console is open it
> captures mouse input, so the uploader's "OK" alert cannot be clicked and every
> click is swallowed (the game may play its error beep). Close the console first
> with the **X button in its upper-left corner** (or press the console key), then
> click **OK**. Keyboard `Tab` / `Enter` also dismisses the alert while the
> console is open.

## Workshop description

The in-game uploader only writes `Version: 1.0.0` and ignores descriptions on
existing items, so the Steam Workshop description is maintained by hand. The
paste-ready text is in [`workshop_description.txt`](workshop_description.txt).

## Notes

- If you want the mission to carry the full spacecraft hold, use a larger LV or
  several LVs. The check intentionally rejects a plan whose fixed cargo alone
  exceeds the LV.
- Built against Solar Expanse 0.26.12.2.15 (Unity 2022.3.22f1) and BepInEx
  5.4.23.6.

## License and credits

The plugin's own code is MIT licensed (see `LICENSE`). BepInEx and Harmony are
compile-time references and are not redistributed in this repository; see
`THIRD_PARTY_NOTICES.md`.

Solar Expanse and all related content are © SpaceOps. This is an unofficial,
fan-made, AI-generated mod with no affiliation with or endorsement from
SpaceOps. All rights to the game and its assets remain with them.

Repository: <https://github.com/Grokent/solar_expanse_cyclic_launch_fix>

