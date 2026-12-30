$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root = $PSScriptRoot
$hash = [System.Security.Cryptography.SHA256]::Create()
try {
    foreach ($row in [IO.File]::ReadAllLines((Join-Path $root 'SHA256SUMS'))) {
        if ($row -notmatch '^([0-9a-f]{64})  ([A-Za-z0-9_./\u4e00-\u9fff-]+)$') { throw "Bad checksum line: $row" }
        $path = [IO.Path]::GetFullPath((Join-Path $root $Matches[2]))
        if (!$path.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid path' }
        $actual = [BitConverter]::ToString($hash.ComputeHash([IO.File]::ReadAllBytes($path))).Replace('-','')
        if ($actual -ne $Matches[1]) { throw "Digest mismatch: $path" }
    }
} finally { $hash.Dispose() }
Write-Output 'SHA256SUMS passed'
$dest = Join-Path ([IO.Path]::GetTempPath()) ('ShinyPilot-Check-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dest | Out-Null
foreach ($module in @('Gen3','Gen4','Gen5','Gen6','Gen7','Host')) {
    Push-Location (Join-Path $root "src\$module")
    try {
        & $compiler "/out:$dest\$module.exe" '@sources.rsp'
        if ($LASTEXITCODE -ne 0) { throw "Compilation failed: $module" }
        Write-Output "PASS $module"
    } finally { Pop-Location }
}
Write-Output "Compile-only output: $dest"

