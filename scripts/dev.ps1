# Starts the API (http://localhost:5080), then the web app (http://localhost:5173). Ctrl+C stops both.
# Each needs the other, so if either one stops, this stops the other and reports an error.
param([switch]$OpenBrowser)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path $PSScriptRoot -Parent
$web = Join-Path $root 'src\FullStackInterview.Web'
$api = Join-Path $root 'src\FullStackInterview.Api'
$running = [ordered]@{}

function Assert-Running {
    foreach ($name in $running.Keys) {
        if ($running[$name].HasExited) { throw "The $name stopped, so everything was stopped. The reason should be in the messages above." }
    }
}

function Wait-Ready($name, $url) {
    $deadline = (Get-Date).AddMinutes(2)
    while ($true) {
        Assert-Running
        try { $null = Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 5; break }
        catch { if ((Get-Date) -gt $deadline) { throw "The $name did not answer at $url within 2 minutes." } }
        Start-Sleep -Milliseconds 300
    }
    Assert-Running # Something else may have answered on that port.
}

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    throw 'Node.js is not installed. Run: winget install OpenJS.NodeJS.LTS   Then open a new terminal.'
}

Push-Location $web
try {
    if (-not (Test-Path 'node_modules')) { npm ci; if ($LASTEXITCODE) { throw 'npm ci failed.' } }

    Write-Host 'Building the API'
    dotnet build $api --nologo --verbosity quiet
    if ($LASTEXITCODE) { throw 'The API did not build. The errors are above.' }

    $running['API'] = Start-Process dotnet -ArgumentList 'run', '--no-build', '--project', "`"$api`"" -NoNewWindow -PassThru
    Wait-Ready 'API' 'http://localhost:5080/health/ready'

    # The full path lets FullStackInterview.ps1 recognize a leftover copy.
    $running['web app'] = Start-Process node -ArgumentList "`"$web\node_modules\vite\bin\vite.js`"" -WorkingDirectory $web -NoNewWindow -PassThru
    Wait-Ready 'web app' 'http://localhost:5173'

    Write-Host "`nFullStackInterview is ready at http://localhost:5173. Keep this window open; Ctrl+C stops it.`n" -ForegroundColor Green
    if ($OpenBrowser) { Start-Process 'http://localhost:5173' }

    while ($true) { Assert-Running; Start-Sleep -Milliseconds 500 }
}
finally {
    # /T also stops the server process that "dotnet run" started.
    foreach ($process in $running.Values) {
        if (-not $process.HasExited) { taskkill /PID $process.Id /T /F | Out-Null }
    }
    Pop-Location
}
