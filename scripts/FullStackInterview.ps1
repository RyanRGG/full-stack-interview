# Starts FullStackInterview and opens http://localhost:5173 in the default browser. Ctrl+C stops it.
# Copies left over from an earlier run are stopped first. Other programs are never touched.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

function Get-PortOwner {
    # 5080 is the API and 5173 is the web app.
    Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue |
        Where-Object { $_.LocalPort -in 5080, 5173 } |
        Sort-Object OwningProcess -Unique
}

foreach ($connection in Get-PortOwner) {
    $process = Get-CimInstance Win32_Process -Filter "ProcessId = $($connection.OwningProcess)"
    if (-not $process) { continue } # It ended in the meantime.

    # Ours run from the project folder: the API's .exe, or Node running the web app's copy of Vite.
    $location = "$($process.ExecutablePath) $($process.CommandLine)".Replace('/', '\')
    if ($location.IndexOf("$root\", [StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw "Port $($connection.LocalPort) is used by another program: $($process.Name) (process $($process.ProcessId)). Close it and try again."
    }

    Write-Host "Stopping old $($process.Name) (process $($process.ProcessId))"
    Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue
}

$deadline = (Get-Date).AddSeconds(10)
while (Get-PortOwner) {
    if ((Get-Date) -gt $deadline) { throw 'The old copy did not stop. Close its window and try again.' }
    Start-Sleep -Milliseconds 200
}

# dev.ps1 keeps this window busy, so a background job opens the browser once both halves answer.
$browser = Start-Job {
    $deadline = (Get-Date).AddMinutes(2)
    foreach ($url in 'http://localhost:5080/health/ready', 'http://localhost:5173') {
        while ($true) {
            try { $null = Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 5; break }
            catch { if ((Get-Date) -gt $deadline) { return } }
            Start-Sleep -Milliseconds 500
        }
    }
    Start-Process 'http://localhost:5173'
}

try { & (Join-Path $PSScriptRoot 'dev.ps1') }
finally { Remove-Job $browser -Force }
