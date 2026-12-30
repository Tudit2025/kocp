Asset layout
============

Art/        Shared materials, character/weapon/map art, shaders and textures.
Audio/      Prepared audio, cues, mixers, source manifests and licenses.
Code/       Runtime modules, explicit adapters, samples and module tests.
Editor/     Asset generators, scene composition, inspection and validation.
Game/       Gameplay prefabs, profiles, catalogs and scene assembly data.
Maps/       MSFR source maps and supporting textures.
Resources/  Runtime-loaded resources, including combat HUD weapon icons.
Scenes/     ParkPrototype03, CharacterDemo, AppearanceWardrobe, WorldMapDemo.
Settings/   Render pipeline, renderer, volume and input configuration.

Prototype03 and Appearance03 are the maintained character/body catalog.
Production assets retain their existing .meta GUIDs and mesh subasset IDs.
Preview-named meshes/materials can be live editor or prefab dependencies;
never delete them by name alone. Rendered review images are disposable.

Canonical English documentation: Docs/README.md.
Retention and isolated production workflow: Docs/standards/asset-maintenance.md.
Runtime ownership: Docs/standards/system-boundaries.md.
