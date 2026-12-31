# MNO Multiplayer

MNO's own multiplayer for Sea Power, built to run with the whole Modern Naval
Operations mod list under Keel. Written in-house; MIT, like MNO's other code.

**State: stage 1 written, not yet run in the game.** The core is built and
tested without the game (21 tests). The plugin compiles against game builds
0.9.3-261116 and the current beta and builds reproducibly; whether it works in
the game is what `PC-TEST-STAGE-1.md` is for.

## Design in one paragraph

The host's game runs the whole battle. Guests load the host's save, show the
battle from the snapshots the host sends, and send their orders to the host,
which carries them out with the game's own calls. Every mod that changes how a
battle runs therefore acts once, on the host, and two games never have to agree
on a simulation. Co-op comes first; teams, per-guest snapshots and host-side
checks of every order are in the protocol from version 1 so that versus needs no
rewrite.

## What is here

| File | What it does |
| --- | --- |
| `src/Core/Wire.cs` | Fixed little-endian message layouts, bounds-checked reads, stable hashes |
| `src/Core/SessionManifest.cs` | Game build, every enabled mod with version and load order, battle settings; one digest to compare, and the differences by name when it does not match |
| `src/Core/Protocol.cs` | The messages: hello, welcome, refuse, chunk, snapshot, order, clock |
| `src/Core/Chunks.cs` | Large items (the save) in numbered, checksummed pieces |
| `src/Core/Snapshots.cs` | Drawing a unit smoothly between two snapshots |
| `src/Core/Clock.cs` | Shared time: anyone may pause, the slowest wish wins |
| `src/Core/Seats.cs` | Teams and who may order which unit |
| `src/Core/Reliable.cs` | Ordered, once-only delivery over a lossy link, with no socket in it |
| `src/Core/UdpLink.cs` | Plain UDP for a LAN and for two copies of the game on one PC |
| `src/Core/Sessions.cs` | The host's and the guest's side of a session, against two small interfaces to the game |
| `src/Plugin/Plugin.cs` | The BepInEx plugin: window, settings, session start and stop |
| `src/Plugin/GameBridge.cs` | Every call into the game: mod list, save, load, unit states |
| `src/Plugin/Puppets.cs` | On a guest: places units from the host's snapshots, stands the guest's AI down |

The core targets `netstandard2.0`, references no game, loader or third-party
library, and no packet is larger than 1,000 bytes.

## Build

```bash
integration/multiplayer/build.sh <output folder> <game libraries folder>
```

The script lists the game files it needs; they come from your own game and are
not in this repository. Two builds from the same inputs are byte-identical.

## Tests

```bash
integration/multiplayer/tests/run-tests.sh
```

Needs only the .NET 8 SDK. The tests include a 215-mod session check, an 8 MB
save through shuffled and repeated chunks, 3,000 messages over a link that loses
30% of its packets, 200,000 damaged messages against the decoder, and a whole
session over real UDP on loopback: join, receive a 2 MB save, follow 30 ships,
give an order.

## Next

Run the stage 1 test, then stage 2: guests give orders and share the clock.
Steam relay and invites come with the release stage. Keel loads the plugin as
it loads any BepInEx plugin; Rigging is used only if a feature needs it, and
then only with its author's written permission.
