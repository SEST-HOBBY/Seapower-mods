# Towed sonar control

Enable **Towed sonar control** under **Ships and visuals** and restart Sea Power.
In the vessel INI, add the following key to the sonar that needs a second array.
Keep the existing cables, deployment limits and animations on both systems.

```ini
[SensorSystem12]
Type=Sonar
SystemName=eu_Atlas_ACTAS
DeployWithSensor=eu_Atlas_TAS
```

Use a unique SystemName on the same vessel, or a section name such as
`DeployWithSensor=SensorSystem17`. Leave the companion's key empty.
Missing, ambiguous, self-referencing and cyclic links are ignored.
Clip-on arrays and dipping sonars are excluded.

- Deploying the fish also deploys its companion. The array can operate alone.
- Retracting the fish leaves the array out. Retracting the array also recalls the fish.
- The default group deployment still selects passive arrays. Deployment including
  active systems requests both. Native deployment limits and damage still apply.
- Use **Active** to stop pinging without retrieving the fish. Normal VDS deployment
  starts the transmitter. The group active command also controls linked active-only
  transmitters. A silent active-only fish has no passive listening mode.

Omit the key to keep the original controls.
