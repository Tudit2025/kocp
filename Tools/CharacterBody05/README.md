# Body05 low-poly authoring

Read [the body specification](../../Docs/guides/character-body05.md) for reference direction,
measurements, source licensing, build commands and integration limits.

`Sources/MakeHuman` contains pinned CC0 asset data only. `References` contains
Thunder Tier One observational screenshots, which are not model or texture inputs.
`build_body.py` is an independent NumPy-based mesh processor; it does not import
MakeHuman application code. `body.json` is the generated Unity authoring input.

Interchange assets and the native prefab live in `Assets/Art/Characters/Body05`.
Temporary HTML, screenshots and reports live in `output/character-body05`.

The delivered body has 3,562 triangles (budget 3,600), 22 rig nodes, three weights
per vertex and metric face UVs. `stylize.py` consolidates the source rig and applies
bilaterally symmetric reduction through `simplify.mjs`. Node.js runs the pinned
meshoptimizer 1.3.0 WebAssembly module in `Vendor/meshoptimizer`; its MIT license
and SHA-256 manifest are retained there. Generation verifies both source manifests.
No network or package installation is required for a normal rebuild.
