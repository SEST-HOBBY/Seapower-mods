# MNO Multiplayer

MNO's own multiplayer for Sea Power, built to run with the whole Modern Naval
Operations mod list under Keel. Written in-house; MIT, like MNO's other code.

**State: stage 0.** The core in this folder is built and tested. Nothing here
touches the game yet, and nothing has been run in the game.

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

The core targets `netstandard2.0`, references no game, loader or third-party
library, and no packet is larger than 1,000 bytes.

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

Stage 1 is the game layer: two copies of the game on one PC, the guest loads the
host's save and its ships follow the host's. Steam relay and invites come with
the release stage. Keel loads the mod as it loads any plugin; Rigging is used
only if a feature needs it, and then only with its author's written permission.
