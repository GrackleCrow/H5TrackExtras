# H5 Track Extras

A plugin for NASCAR Heat 5 that gives add-on tracks features the track loader doesn't have. Tracks made with
[AC2NH5](https://github.com/GrackleCrow/AC2NH5) need it: without it the AI drives into the pit wall.

It only acts for add-on tracks that ask for a feature, and no game file is modified.

| Feature | Where it is set | What it does |
|---|---|---|
| AI settings | `ai.<field>` in `slot.txt` | sets the game's AI values for that track, such as where the AI drives on pit road |
| Field cap | `max_cars` in `slot.txt` | limits the field at a track with fewer than 40 pit stalls |
| Career slot | `career_replaces` in `slot.txt` | puts the track into career and season schedules in place of a stock track |
| Ambience | `ambience.txt` | crowd, pit road and cone sounds |

If the running track loader already has the AI settings, career slot or ambience feature, the plugin leaves that one to the loader.

## Install

You need NASCAR Heat 5 on PC and **H5 Core**, which starts the plugin. H5 Core is a separate mod and isn't included:
get it from the [NASCAR Heat Modding Discord](https://discord.gg/nascar-heat-5-modding-1543811899009794070).

1. Close the game.
2. Download `H5TrackExtras-1.0.zip` from the [releases page](https://github.com/GrackleCrow/H5TrackExtras/releases) and put
   `H5TrackExtras.dll` in `H5TrackLoader\plugins\` inside the NASCAR Heat 5 folder. Replace an older copy if there is one.
3. Start the game. `H5TrackLoader\track_extras.log` should say `H5 Track Extras 1.0 started`.

To uninstall, delete the file.

Some track packages, such as Daytona Road Course, include an early build of this plugin. H5 Core uses the copy with the highest file
version, so 1.0 has file version 1.3.0.0, above all of those.

## For track makers

These lines go in the track's `slot.txt`:

```ini
max_cars = 35
career_replaces = WatkinsGlen
career_replaces.Truck17 = none
ai.pit_side = -1
ai.pit_offset1 = 0
ai.ontrack_pitting_lat_offset = 1.5
```

- `max_cars` drops AI cars from the end of the field, never the player or the pace car. It does nothing in multiplayer.
- `career_replaces` takes one or more track ids separated by commas. Add `.Cup`, `.Xfinity17` or `.Truck17` for one series; `none` turns it off.
  Nothing is saved, so removing the line brings the stock schedule back.
- `ai.<field>` accepts any whole number, decimal or true/false field of the game's AI table. The log shows each old and new value, and marks
  unknown names and values it can't read.

`ambience.txt` sits next to `slot.txt`. Coordinates are Unity world positions:

```ini
crowd = name | size 0-2 | x y z | qx qy qz qw | ax ay az bx by bz; ...
ambient = name | FMOD event | x y z | cutscene audio 0/1 | cutscene type | at raceday 0/1
cone_sounds = 1
```

**Car trace** helps to find out where the AI drives. Put `<track id> <x> <z> <radius>` in `H5TrackLoader\car_trace.txt`, and every car
inside that circle is written to `car_trace.csv` ten times a second, up to 400,000 rows. Without that file it is off. Don't ship a track with it.

## Build

On Linux with Mono's `csc`, the game and H5 Core installed:

```bash
./build.sh
```

Set `GAME` to the NASCAR Heat 5 folder if it isn't in the default Steam library. The result is `build/H5TrackExtras.dll`.

## Licence

By GrackleCrow, under the [MIT licence](LICENSE). This is a fan project. It isn't affiliated with or endorsed by NASCAR or the makers
of NASCAR Heat 5.
