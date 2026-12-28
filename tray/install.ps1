# Installs Live Status Tray, or updates it, and starts it:
#   irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
# Downloads the source from GitHub, builds it with the .NET SDK and puts it into %LOCALAPPDATA%\Programs\LiveStatusTray.
# Needs no administrator. As a file it also takes -Ref (branch or tag), -From (a local tray folder), -To and -NoStart.
& {
    param(
        [string]$Ref = 'main',
        [string]$From,
        [string]$To = "$env:LOCALAPPDATA\Programs\LiveStatusTray",
        [switch]$NoStart
    )
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $sdks = if (Get-Command dotnet -ErrorAction SilentlyContinue) { @(dotnet --list-sdks) } else { @() }
    if (-not ($sdks | Where-Object { [int]($_ -split '\.')[0] -ge 11 })) {
        throw 'Live Status Tray needs the .NET 11 SDK: https://dotnet.microsoft.com/download/dotnet/11.0'
    }
    $exe = Join-Path $To 'LiveStatusTray.exe'
    # Never clear out a folder that is something else.
    if ((Test-Path $To) -and (Get-ChildItem $To -Force | Select-Object -First 1) -and -not (Test-Path $exe)) {
        throw "$To holds other files. Nothing was changed."
    }

    $work = Join-Path ([IO.Path]::GetTempPath()) ('lst-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory $work | Out-Null
    try {
        if (-not $From) {
            Write-Host "Downloading from GitHub ($Ref)..."
            Invoke-WebRequest -UseBasicParsing "https://github.com/cfdfireman/Claude-Live-Status/archive/$Ref.zip" -OutFile "$work\s.zip"
            Expand-Archive "$work\s.zip" "$work\s"
            $From = Join-Path (Get-ChildItem "$work\s" -Directory | Select-Object -First 1).FullName 'tray'
        }
        if (-not (Test-Path "$From\LiveStatusTray.csproj")) { throw "There is no tray app in '$Ref'." }

        Write-Host 'Building...'
        New-Item -ItemType Directory "$work\b" | Out-Null
        Copy-Item "$From\LiveStatusTray.csproj" "$work\b"
        Copy-Item "$From\src" "$work\b\src" -Recurse
        $log = dotnet publish "$work\b\LiveStatusTray.csproj" -c Release -o "$work\out" -p:DebugType=none --nologo
        if ($LASTEXITCODE -ne 0) { $log | Write-Host; throw 'The build failed. Nothing was changed.' }

        # Only one copy can run: the installed one has to go to be replaced, any other to make room for it.
        $running = @(Get-Process LiveStatusTray -ErrorAction SilentlyContinue | Where-Object { -not $NoStart -or $_.Path -eq $exe })
        if ($running) { $running | Stop-Process -Force; $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue }

        New-Item -ItemType Directory -Force $To | Out-Null
        Get-ChildItem $To -Force | Remove-Item -Recurse -Force
        Copy-Item "$work\out\*" $To -Recurse
        Write-Host "Installed in $To"
        if (-not $NoStart) {
            $link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'Live Status Tray.lnk'))
            $link.TargetPath = $exe
            $link.WorkingDirectory = $To
            $link.Save()
            # By way of Explorer: started from here it would end with this terminal, where that ends all it started.
            Start-Process explorer.exe "`"$exe`""
            $until = (Get-Date).AddSeconds(15)
            while (-not (Get-Process LiveStatusTray -ErrorAction SilentlyContinue) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 300 }
            if (Get-Process LiveStatusTray -ErrorAction SilentlyContinue) { Write-Host 'Started. Look for the icon by the clock, or behind the ^ arrow there.' }
            else { Write-Warning 'Installed, but it did not start. Open "Live Status Tray" from the Start menu.' }
        }
    } finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
} @args
