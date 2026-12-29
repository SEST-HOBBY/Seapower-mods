# Folded F-15 wheel out of its bay: hand-over and play test

Owner's report, 25 December 2026, on an F-15EX that had taken off from an
airfield: a main wheel stands out beside the conformal tank with the gear up.

Cause, seen on the PC: the MQ-25 Stingray mod (Workshop 3851166726,
`MQ25StingrayPlugin` 1.3.1) puts its wheel script on every aircraft with parts
named like its own. The F-15EX's wheels turn about the top of the leg, so while
the jet taxis the wheel swings round the leg, and it stays where it was after
take-off.

Fix: `runtime/StingrayWheels.cs` lets that mod's step act on the Stingray only.
Off switch in `sest_runtime.ini`: `StingrayWheelsOnly=0`. The mod's files are
not changed. **Not run in the game yet.** The tests run it against the author's
own DLL and a stand-in for a later version; no Unity is involved.

The Stingray mod also puts its nose gear script on aircraft with a `Gear_Nose`
part. It hides that part past 97.5 degrees. The RAAF F-35A's folds to 87.3, so
nothing was hidden there.

For the integrator: rebuild the Runtime, and with it the two plugins that pin
its hash. The review tests need `3851166726/MQ25StingrayPlugin.dll` in the
references folder; without it that one test is skipped and says so.

## Play test, both game versions

1. `Player.log` at start: "Stingray wheels installed". In `LogOutput.log`,
   "Attached ... Wheel" lines name `usn_mq-25a` only.
2. F-15EX, Air To Air Long Range, from an airfield: wheels stay on their legs
   on the apron and while taxiing, and are gone inside the fuselage once folded.
   Again with time compression.
3. MQ-25 from a carrier or airfield: its wheels still roll, and its refuelling
   hose still comes out for a receiver.
