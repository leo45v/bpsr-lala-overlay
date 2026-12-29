# BPSR Lala Overlay

Overlay for **Blue Protocol: Star Resonance**. It shows the way and the timers of the Nappo dungeon
(Illusion-Shroud Illusory Moonveil Wilds, Hard and Master). It appears and hides by itself.
Interface in English and Spanish.

## Download

**[Latest version](https://github.com/leo45v/bpsr-lala-overlay/releases/latest)**

- `LalaOverlay.exe`: a single file.
- `LalaOverlay.zip`: the same program in a folder, with instructions.

Later versions are installed from the app itself, with the **Update** button.

It needs:

- [Npcap](https://npcap.com/#download)
- [.NET 9 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/9.0)

The program is not signed with a commercial certificate, so Windows may show a warning, and Smart App Control may block it.

## What it shows

- Door room: what is behind each door and the one the shining Nappo points at.
- Bomb room: the shortest route through the footprints, and where to use Search.
- Golden Nappo: the cloud where it hides and the jumps to get there.
- Shield Silver Nappo: when to block.
- Final fight: timer bars, bombs, clone arrows, slashes and hide and seek.

- Raid Twilight's Edge: alerts for Lampsis (Polar Night, Hard, Nightmare and Midnight Sun).
- Buffs and cooldowns: bars per class with your buffs, your skill cooldowns or your party's buffs, and on-screen alerts with no voice. Share a bar or a whole preset with a short code; importing never overwrites yours. Off by default; when off it reads nothing.
- Character stats panel.

Press `Ctrl+Shift+M` to move and resize the map, the arrow and the alerts.
The full instructions are in [README.txt](README.txt).

## How it works

It only reads a copy of the data that reaches the game over the network. It does not modify the game or send anything to it.
It is an unofficial third-party tool; use it at your own discretion.

Error reports are optional: the first time, the app asks if it may send one when the numbers of a fight do not add up. A report has what failed, the boss, what happened in the fight, its players (name, class and damage), the settings of the meter and how busy the PC was. You can read each one and change your answer in the app.

## Build

```
dotnet build src -c Release
```

## Credits and license

Skill and buff names, icons, class emblems and colors, and the cooldown formula come from
[resonance-logs-cn](https://github.com/fudiyangjin/resonance-logs-cn), licensed under AGPL-3.0.
The damage meter counts damage the same way as resonance-logs-cn and
[ZDPS](https://github.com/Blue-Protocol-Source/BPSR-ZDPS) (MIT); its skill, imagine and monster names, the skill icons in iconos/skills, and what each food and serum gives, come from ZDPS,
and which monsters are bosses or elites, the talent trees and the talent icons from resonance-logs-cn.
The names, effects and icons of the emblem nodes are those shown by the planner of [Maxroll](https://maxroll.gg/).
This project is therefore licensed under the [GNU Affero General Public License v3.0](LICENSE).
