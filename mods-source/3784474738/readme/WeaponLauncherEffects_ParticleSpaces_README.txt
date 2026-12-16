Particle movement

World particles stay behind as the emitter moves. Local particles move with it.

Steps

1. Open the effect INI. Choose World or Local in [Main].
2. Check Space separately in velocity, force and limit sections. Mixed spaces are valid.
3. Set the start time and duration in the effect. Restart and inspect it on a moving model.

[Main]
SimulationSpace=World
[VelocityOverLifetime]
Space=World
