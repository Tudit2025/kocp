# Body05 stylized adult base

3,562 triangles within the project's 3,600 budget; 1.80 m tall, 7.58 heads.
22 project rig nodes, at most three normalized weights, one shared flat-skin material.
Metric face UV splits produce 10,686 render vertices from 1,783 geometric vertices.

OBJ is static triangulated geometry. GLB carries the same surface, 22-node skeleton,
skinning and an unlit material. The native Unity mesh additionally carries GripCurl_L
and GripCurl_R, with four progressive frames each. UVs overlap by design.

The anatomical source is MakeHuman CC0 asset data; its license is in LICENSE.md.
See [the specification](../../../../Docs/guides/character-body05.md) for source attribution,
dimensions, rebuild commands and verification. The prefab is independent of the
current gameplay catalog. Appearance05 supplies the fitted wardrobe for this bind space.
