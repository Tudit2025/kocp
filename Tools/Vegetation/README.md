# Vegetation review tools

The maintained [controller contract](../../Docs/guides/dynamic-grass-controller.md) describes wind, 64 interactor slots, lifecycle and current limits. Inspect the live result in ParkPrototype03.

`Tools > KOCP > Vegetation > Build Dynamic Grass Demo` creates an unsaved demo and fresh frames under `Temp/DynamicGrassFrames`. `python Tools/Vegetation/export_demo.py` encodes them with FFmpeg. The movie/GIF, HTML page and previous validation results are disposable; regenerate them for the revision under review.

Run the vegetation EditMode tests for slot capacity/rejection, update/removal/timeout, teleports, input validation, bus reconnect and material restoration. Fresh fixed-camera GPU views verify bending, recovery and height filtering. Per-block interactor filtering is still tracked by `TODO(GRASS_BLOCK_INTERACTION)`; it is separate from park chunk culling. No target-device performance claim follows from a sample recording.
