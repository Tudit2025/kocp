Combat HUD icon production
==========================

Runtime icons are Assets/Resources/CombatHud/Weapons/<id>.png: white RGB,
transparent alpha, 512 x 256, with antialiased edges and Sprite import settings.
Keep these textures and their .meta files. PlayerCombatHud renders existing
state; ParkCombatHud adapts weapons and forwards equipment requests. Reserved
slots do not imply implemented inventory, cooldowns or skills.

The original batch's manifest, reference snapshots, prompt, processing code
and workflows are reproducible production inputs. Supplemental icons are
rendered directly from weapon meshes. For BM4/M500 use the exact-reference
finish to avoid invented magazines; finalize_assets.py applies that correction.
GAli is also mesh-rendered: use Tools/Weapons/build-gali.ps1. The manifest's
UnityMesh method preserves that runtime icon during the original ComfyUI finish.
Its user-selected source is catalog.referenceImage, not the external AR photo.

Original workflow requires the existing local ComfyUI installation, Park HUD
custom nodes and configured FLUX.2 Klein/Qwen/VAE files. It does not download
models. Machine-local paths can be supplied through supported overrides,
including KOCP_COMFY_PYTHON where the runner selects Python.

python Tools/WeaponHud/prepare_workflows.py
powershell -File Tools/WeaponHud/start_comfy.ps1
python Tools/WeaponHud/run_workflow.py
powershell -File Tools/WeaponHud/validate.ps1

Use finalize_assets.py with the workflow Python environment when reprocessing
existing raw output. Do not treat removed raw images as a persistent input;
regenerate them first. Keep workflows and source references; remove contact
sheets, runtime screenshots, run receipts and one-run verification summaries
after review. See Docs/standards/weapon-asset-production-standard.md.
