param(
    [string]$ComfyRoot = 'D:/Comfy-Desktop/ComfyUI-Installs/t1t/ComfyUI',
    [string]$Models = 'D:/Comfy-Desktop/ComfyUI-Shared/models'
)
$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
foreach ($folder in @('generated','runtime/temp','runtime/input','runtime/user')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $taskRoot $folder) | Out-Null
}
Push-Location $ComfyRoot
try {
    & "$ComfyRoot/.venv/Scripts/python.exe" -B -u main.py --listen 127.0.0.1 --port 8190 `
        --models-directory $Models --output-directory "$taskRoot/generated" `
        --temp-directory "$taskRoot/runtime/temp" --input-directory "$taskRoot/runtime/input" --user-directory "$taskRoot/runtime/user" `
        --disable-all-custom-nodes --whitelist-custom-nodes park_hud --disable-api-nodes --disable-auto-launch `
        --lowvram --reserve-vram 1 --use-pytorch-cross-attention --disable-pinned-memory `
        --disable-async-offload --disable-dynamic-vram --disable-cuda-malloc
} finally { Pop-Location }
