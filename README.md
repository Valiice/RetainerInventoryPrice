# Retainer Inventory Price

[![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/Valiice/RetainerInventoryPrice/total?style=flat-square&color=blue)](https://github.com/Valiice/RetainerInventoryPrice/releases)
[![GitHub Release](https://img.shields.io/github/v/release/Valiice/RetainerInventoryPrice?include_prereleases&style=flat-square&color=green)](https://github.com/Valiice/RetainerInventoryPrice/releases/latest)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2?style=flat-square&logo=discord&logoColor=white)](https://discord.gg/bvsj3ZDWpF)

See what everything on your retainers and in your bags is worth.

The plugin remembers what each retainer holds, looks up prices on [Universalis](https://universalis.app) and adds it all up. The value of each retainer is also shown next to their name in the game's retainer list.

## Installation

1. Add my custom plugin repository: [https://raw.githubusercontent.com/Valiice/DalamudPluginRepo/master/repo.json](https://github.com/Valiice/DalamudPluginRepo)
2. Search for **Retainer Inventory Price** in the Plugin Installer.
3. Install and Enable.

## Usage

1. Open each retainer once at a summoning bell. The game only sends their items while they are open, so the plugin remembers them from then on.
2. Type `/retainerprice`.
3. Click your inventory, crystals or a retainer to see its items, most valuable first. Click Everything to see how your total changed over the last 30 days.

If you dismissed a retainer, right-click it in the window to forget it. A retainer you still have comes back the next time you open it.

## How prices work

- World is the cheapest listing on the home world of the character you are playing. Data centre is the cheapest listing on any world of your data centre.
- High quality items use the cheapest high quality listing, normal items the cheapest normal one. If that quality is not listed, the cheapest listing counts. If nothing is listed at all, the usual sale price counts.
- A listing that asks more than 3 times the usual sale price is ignored, and the usual sale price counts instead. That is the middle one of the last 20 sales. An item nobody has ever bought counts as 0.
- Items that cannot be sold on the market board count as 0.
- Prices refresh once a day. The settings have a button to refresh them right away.
- If Universalis is down, the plugin tries again after 5 minutes, then waits longer each time, up to an hour.

## Help and support

Questions, bug reports and ideas are welcome on Discord: [join Vali's Plugins](https://discord.gg/bvsj3ZDWpF).

The plugin is free and stays free. If you want to say thanks, you can [buy me a coffee on Ko-fi](https://ko-fi.com/valiice).
