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

Press `Ctrl+Shift+M` to move and resize the map, the arrow and the alerts.
The full instructions are in [README.txt](README.txt).

## How it works

It only reads a copy of the data that reaches the game over the network. It does not modify the game or send anything to it.
It is an unofficial third-party tool; use it at your own discretion.

## Build

```
dotnet build src -c Release
```

Some icons come from Resonance Logs.
