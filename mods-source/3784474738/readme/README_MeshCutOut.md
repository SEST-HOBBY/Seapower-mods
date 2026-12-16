# Mesh cutouts

Cut an opening into a model or keep only the surface inside a cutter. The cut leaves open edges.

## Steps

1. Enable **Mesh cutouts** and restart. Open the vessel INI.
2. Add the five CutOut keys below to the existing `[Models]` section or a listed submodel section. Keep its mesh and material keys.
3. Adjust local position, rotation in degrees and nonzero scale. Add `CutOutMeshReverse=true` to keep the inside.
4. Save, select your own unit and press **Ctrl + F10** outside menus and the console.

```ini
CutOutRootMesh=vessels/cutouts/cutout_box.obj
CutOutMesh=cutout_box
CutOutPosition=0,0,0
CutOutRotation=0,0,0
CutOutScale=1,1,1
```

**Ctrl + F10 respawns the unit.** State resets, including aircraft gear and base assignment. Other units retain their models. Restart for changed texture contents or newly added files.

## Custom cutters

Use a static mesh with matching local coordinates across LODs. Export a triangulated OBJ with transforms applied. Keep each solid closed, convex and separate. Open or concave solids can invalidate the whole cutter. Skinned meshes and blend shapes are unsupported. Configure child meshes separately.

The supplied box measures one unit per side. One cutter supports 64 solids, 4,096 vertices, 8,192 triangles and 128 planes per solid. If nothing changes, check the OBJ path, object name and `[MeshCutOut]` log entries.
