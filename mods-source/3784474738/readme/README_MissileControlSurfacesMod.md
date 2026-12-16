# Animated control surfaces

Animate existing fin meshes. The animation changes appearance only.

## Steps

1. Enable **Missile control surfaces**. Open [example_control_surfaces.ini](example_control_surfaces.ini).
2. Use a registered submodel with its origin on the hinge and local +Y along the hinge. Keep the existing position, rotation and material.
3. Mark the part as shown below. Replace the mesh name and omit stage limits for an always-visible part.
4. Restart and inspect a fresh model.

~~~ini
[ControlFinPair1]
Type=None
Mesh=fin_pair
ControlSurface=True
StartStage=3
EndStage=4
~~~

## Optional settings

- ControlSurface=True opts the SubModel in. Type=None is required.
- ControlDirection=Auto/Normal/Reversed optionally overrides fore/aft direction.
- ControlAxis=x,y,z overrides the local hinge, default 0,1,0. It is transformed
  by the neutral SubModel rotation, not specified in missile/world coordinates.
- ControlMaxAngle overrides the global maximum angle, in degrees.
- ControlFullDeflectionRate overrides the rate in degrees/second for full angle.
- ControlResponseTime overrides smoothing in seconds. 0 is immediate.
- ControlPivotPosition=x,y,z gives a pivot in the animated object's parent
  coordinates. Otherwise its transform origin is used. Mesh origins must
  therefore lie on the intended hinge line.
- ControlObject=child/path selects a child instead of the SubModel root.
- ControlStages=1,2,4-6 restricts visibility/animation to those MultiStage stages.
  ControlStage=2 is an alias. Omit both to keep the fin active in all stages.

`StartStage` and `EndStage` are inclusive (1–16). If you also use `ControlStages`, only matching stages in both selections appear. Up to 16 marked parts are supported.
