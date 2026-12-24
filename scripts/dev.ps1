# Starts the API (http://localhost:5080) and the web app (http://localhost:5173). Ctrl+C stops both.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$web = Join-Path $root 'src/FullStackInterview.Web'

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    throw 'Node.js is not installed. Run: winget install OpenJS.NodeJS.LTS   Then open a new terminal.'
}

Push-Location $web
try {
    if (-not (Test-Path 'node_modules')) { npm ci; if ($LASTEXITCODE) { throw 'npm ci failed.' } }
    $api = Start-Process dotnet -ArgumentList 'run', '--project', "`"$root/src/FullStackInterview.Api`"" -NoNewWindow -PassThru
    npm run dev
}
finally {
    # /T also stops the server process that "dotnet run" started.
    if ($api -and -not $api.HasExited) { taskkill /PID $api.Id /T /F | Out-Null }
    Pop-Location
}
