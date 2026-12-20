Hit-zone debug display
======================

ParkPrototype03 and CharacterDemo use the same live enemy overlay. G toggles
it. Red/yellow/cyan/purple identify head/chest/abdomen/lower body; solid spheres
read SphereRadius, dashed spheres read OuterRadius and centres follow bones.
It deliberately draws through cover for diagnosis and does not change damage,
physics, AI visibility or player visibility. Only living enemies are shown.

powershell -File Tools/HitZones/validate.ps1 -Capture

The tool uses its dedicated Library/HitZoneValidation stage and requires at
least six executed tests. It copies only review screenshots, not scene or
character assets. Test XML and captures are disposable after review.
