# HammerPull

A Valheim mod (BepInEx). In the hammer menu, hover over a piece and press **G**. The materials needed to build that piece are moved from nearby chests into your inventory, so you can carry them to a build site.

- Each press pulls one build's worth. Materials you already carry count toward it, so partial materials are topped up to one build. If you already have enough for one build, pressing again pulls another build's worth, and so on until your inventory is full.
- Uses chests within 30m, closest first. It skips tombstones, chests you're not allowed to open (private or under someone else's ward), and chests another player has open. With MultiUserChest installed, chests another player has open are used too: MultiUserChest moves those items, so they arrive a moment later.
- Works alongside AzuCraftyBoxes, MultiUserChest, and AzuAutoStore.

## Install
1. Install [BepInExPack_Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/).
2. Download `HammerPull.dll` from the [latest release](../../releases/latest).
3. Copy it to `.\Steam\steamapps\common\Valheim\BepInEx\plugins\HammerPull\`.

## Config
`BepInEx\config\HammerPull.cfg` is created after the first launch:
- `Pull Key`: default `G`
- `Container Range`: default `30`
- `Show Key Hint`: show `Pull Materials [G]` next to the hammer menu's key hints (Add Favorite, Search, Close Menu). Default `true`

## Build
Requires the .NET SDK on Windows (or `dotnet.exe` from WSL) and Valheim with BepInEx installed.
```
dotnet build HammerPull.csproj -c Release
```
The build copies `HammerPull.dll` into `<Valheim>\BepInEx\plugins\HammerPull\`. If the game is installed somewhere else, pass `-p:ValheimDir="D:\path\to\Valheim"`.
