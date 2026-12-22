# Install TFWR Coach under Proton / Steam Deck

## 1. Find the game

Steam → right-click **The Farmer Was Replaced** → **Manage** → **Browse local files**.

Typical Linux path:

```
~/.steam/steam/steamapps/common/The Farmer Was Replaced/
```

You should see `TheFarmerWasReplaced.exe` and `TheFarmerWasReplaced_Data/`.

## 2. Install BepInEx 5.4.x x64

Download the **BepInEx 5.4.x x64** Windows zip and extract it into the game folder. After extraction you should have:

```
The Farmer Was Replaced/
  TheFarmerWasReplaced.exe
  winhttp.dll
  doorstop_config.ini
  BepInEx/
```

Run the game once and close it. BepInEx will create its folders and log.

## 3. Install TFWR Coach

Copy the release's `BepInEx/plugins/TFWRCoach/` folder into:

```
The Farmer Was Replaced/BepInEx/plugins/TFWRCoach/
```

The folder should contain:

- `TFWRCoach.dll`
- `TFWRCoach.Core.dll`
- `Newtonsoft.Json.dll`

## 4. Launch options (required on the tested Proton setup)

The game did not load BepInEx via Steam until the `winhttp` override was set. Set these launch options for the game in Steam:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

Without this, BepInEx's `winhttp.dll` is not loaded and `LogOutput.log` is never created.

## 5. Verify

Launch the game. The coach panel should appear; `F8` toggles it.

Check the BepInEx log:

```
The Farmer Was Replaced/BepInEx/LogOutput.log
```

Look for:

```
TFWR Coach v0.0.1 loading.
persistentDataPath: ...
TFWR Coach save discovery:
  saves found: ...
  active: ...
  schema keys: ...
```

If the overlay is missing, the log will show whether BepInEx loaded the plugin.

## 6. Steam Deck

Do all of this in **Desktop Mode**. After it works, switch to Game Mode and launch normally.

## Uninstall

Delete `BepInEx/plugins/TFWRCoach/`. Do not delete the rest of BepInEx unless you want to remove all mods.
