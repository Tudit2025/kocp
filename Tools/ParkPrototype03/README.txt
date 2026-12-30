Prototype03 park
================

Assets/Scenes/ParkPrototype03.unity is the first of four build scenes.
It combines one player, three patrol AI, the periodic park, cover/navigation,
vision, dynamic grass, audio, health/ragdoll, weapons and Appearance03.

All actors use Prototype03 bind geometry and current outfit data. Character
prefabs are under Assets/Game/ParkPrototype03/Characters. Meshes in its Meshes
directory include the saved editor appearance; these are production assets
even when their names contain Preview. Runtime hides baked displays and
activates the skinned actor. Clothing does not change health/armor statistics.

WASD moves, Shift runs, Ctrl/C crouches, right mouse aims, left fires and R
reloads. Q/E orbit the camera and the wheel changes camera distance. Z cycles
weapons; 1/2/3 select slots, Alt+1/2/3 camera presets. Use the current runtime
help for diagnostic controls instead of retired screenshot labels.

powershell -File Tools/ParkPrototype03/build.ps1 -CopyBack -CaptureRuntimePreview

The isolated build verifies body/hit zones, appearance, movement, AI, weapon
filters and death/reset before copying declared outputs. Runtime captures and
old result XML are disposable. See Docs/standards/system-boundaries.md and
Docs/guides/world-map-system.md for composition and spatial contracts.
