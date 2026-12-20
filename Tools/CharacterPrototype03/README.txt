Prototype03 authoring
=====================

Maintained body: Assets/Art/Characters/Prototype03/Prototype03.prefab.
Geometry is 1.80 m, 7.5 heads, 3,284 triangles, with a 3,600-triangle budget.
There are 22 rig nodes, one SkinnedMeshRenderer, one shared skin material and
at most three normalized bone influences per vertex. Metric face UV splits
produce 9,852 render vertices. GripCurl_L/R each have four progressive frames.

The OBJ is static geometry. Native Unity assets carry skeleton, skinning,
Avatar and blend shapes. Skin references the existing flat-skin material.
Rig names/hierarchy are stable interfaces; anatomical hand roles are resolved
from bind geometry, not legacy Left/Right names. See the animation standard.

Sources: build_prototype.py, mesh.json and References/sources.json/images.
Reference pictures are observational inputs with their original attribution;
they are not copied models or skin textures. No individual finger chains,
facial rig, eyeballs or teeth are provided. Metric UVs are not a nonoverlapping
paintable skin atlas. Static crossing checks do not certify every animation.

Build from the project root:
python Tools/CharacterPrototype03/build_prototype.py
python Tools/CharacterPrototype03/verify_asset.py
powershell -File Tools/CharacterPrototype03/build_unity.ps1 -Capture

Use collect_references.py only to restore external reference inputs.
Python tooling needs NumPy/Pillow; Unity version is pinned in ProjectSettings.
The Unity builder stages in Temp/CharacterAuthoring. Its preview command
creates an unsaved scene; HTML/PNG capture output is temporary.

Prototype03 imports geometry helpers from CharacterPrototype02, which imports
CharacterPrototype. Prototype02 mesh.json is still a compatibility/comparison
input. Keep those helpers and the required baseline; do not import retired
bodies into Assets. Current wardrobe production is Tools/Appearance03.
