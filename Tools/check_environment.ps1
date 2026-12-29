# Phase 0 check. Read-only: it installs and changes nothing.
$ErrorActionPreference = 'SilentlyContinue'
function Row($name, $value) { '{0,-22} {1}' -f $name, $(if ($value) { $value } else { 'not found' }) }

Row 'Windows' (Get-CimInstance Win32_OperatingSystem).Caption
Row 'GPU / VRAM / driver' (nvidia-smi --query-gpu=name,memory.total,driver_version --format=csv,noheader)
Row 'Python' (python --version 2>&1 | Select-Object -First 1)
Row 'uv' (uv --version)
Row 'Git' (git --version)
Row 'Git LFS' (git lfs version)
Row 'Node' (node --version)

$blender = @((Get-Command blender).Source) + (Get-ChildItem 'C:\Program Files\Blender Foundation\*\blender.exe', 'D:\blender*\blender.exe', 'D:\blender*\*\blender.exe', 'D:\*\blender*\blender.exe', 'D:\SteamLibrary\steamapps\common\Blender\blender.exe').FullName |
    Where-Object { $_ } | Select-Object -Unique
if (-not $blender) { Row 'Blender' $null }
foreach ($exe in $blender) { Row 'Blender' ("{0}  {1}" -f (& $exe --version | Select-Object -First 1), $exe) }

$editors = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor', 'D:\Unity\Hub\Editor', 'D:\Unity' -Directory | Where-Object { Test-Path "$($_.FullName)\Editor\Unity.exe" }
if (-not $editors) { Row 'Unity' $null }
foreach ($editor in $editors) { Row 'Unity' $editor.FullName }
foreach ($drive in Get-PSDrive -PSProvider FileSystem) { Row "Free on $($drive.Name):" ("{0:N0} GB" -f ($drive.Free / 1GB)) }
