# Better Together (Cities: Skylines)

Source code of **[Better Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3857219661)**, a Cities: Skylines mod by NerdTV4K.

> The code is published so you can see exactly what the mod does. See [LICENSE](LICENSE) – reading, building for yourself and reporting bugs is welcome; re-uploading the mod or reusing the code requires permission.

## What it does

In the game everyone walks and drives alone, even small children. This mod makes people do things together.

- **Families** (`Rodziny.cs`) – household members join someone going to a shop or a park, walk side by side, share the car and come back together. A parent walks the child to school.
- **Walking in a group** (`Szyk.cs`) – near the camera the group keeps one pace and walks in pairs, about 1 m apart.
- **Shared rides** (`Przejazdy.cs`) – a driver stops for co-workers who live along the route (at most 3 passengers and 2 stops) and takes them back after work. Parents can drop a child off near the school on the way.
- **Kids, shopping and tourists** (`Dodatki.cs`) – an adult picks the child up from school, small kids don't wander alone, people coming back from work stop at a shop near home, tourists form groups of 2 to 4.
- **Scan** (`Przeglad.cs`) – looks at 1/16 of all people per simulation frame, so the cost stays small.
- **Statistics window** (`Statystyki.cs`) – Alt+B, live and total counters for everything the mod does. Live numbers are counted only while the window is open; nothing is saved in the city.
- **Options** (`Mod.cs`) – a switch for each part and three chance sliders, stored in the game's own settings file `NerdTVRazem.cgs`.
- **Languages** (`Tlumaczenia.cs`) – all 9 game languages, picked from the game's language setting.

No Harmony patches. Nothing is stored in the save. On an error the mod turns itself off until the game is restarted and logs it as `[Razem]` in `output_log.txt`.

## Repository layout

| Folder | Contents |
|---|---|
| `mod/` | The mod itself |
| `shared/` | Code shared by all NerdTV mods (welcome window, options style) |

Comments and identifiers are mostly in Polish.

## Building

Requirements: .NET SDK (6 or newer) and Cities: Skylines.

```
dotnet build mod -c Release -p:SteamLibrary="D:\SteamLibrary\steamapps"
```

`SteamLibrary` defaults to `C:\Program Files (x86)\Steam\steamapps` (see `Directory.Build.props`). The built `Razem.dll` goes to `wydanie/`: copy it into a folder in `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\` to test locally (disable the Workshop version first).

## Reporting bugs

Open an issue here, comment on the Workshop page or write on [Discord](https://discord.gg/WgwxpsVKrb). Please include what happened, your list of enabled mods and `output_log.txt` from `Cities_Data`.

## Support

The mod is and will stay completely free. If you like it and want to support further development:

[![Buy Me a Coffee](assets/bmc_srodek.png)](https://buymeacoffee.com/NerdTV) (card, Apple/Google Pay)

[![Donate via Tipply](assets/tipply_en_c.png)](https://tipply.pl/@NerdowniaTV) (BLIK, Polish bank transfer)
