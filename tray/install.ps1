# Installs Live Status Tray, or updates it, and starts it:
#   irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
# Downloads the ready-built app from this repository's releases, checks it, and puts it into
# %LOCALAPPDATA%\Programs\LiveStatusTray. Needs neither .NET nor an administrator.
# As a file it also takes -File (an app already here, instead of the download), -To and -NoStart.
# For a new version tray/release.ps1 sets the two lines beneath.
& {
    param([string]$File, [string]$To = "$env:LOCALAPPDATA\Programs\LiveStatusTray", [switch]$NoStart)
    $Version = '0.14.0'
    $Sha256 = '1FCB332FA55F4E4D052D3F8C36820019262BF2E0975FD9BEDB14D1721DB2765A'

    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

    $exe = Join-Path $To 'LiveStatusTray.exe'
    # Never clear out a folder that is something else.
    if ((Test-Path $To) -and (Get-ChildItem $To -Force | Select-Object -First 1) -and -not (Test-Path $exe)) {
        throw "$To holds other files. Nothing was changed."
    }

    $work = Join-Path ([IO.Path]::GetTempPath()) ('lst-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
    New-Item -ItemType Directory $work | Out-Null
    try {
        $new = "$work\LiveStatusTray.exe"
        if ($File) { Copy-Item $File $new }
        else {
            Write-Host "Downloading Live Status Tray $Version (about 55 MB)..."
            Invoke-WebRequest -UseBasicParsing "https://github.com/cfdfireman/Claude-Live-Status/releases/download/tray-v$Version/LiveStatusTray.exe" -OutFile $new
        }
        # What arrived has to be the very file this script was made for.
        if ((Get-FileHash $new -Algorithm SHA256).Hash -ne $Sha256) { throw 'The file is not the one expected. Nothing was changed. Please try again in a few minutes.' }

        # Only one copy can run: the installed one has to go to be replaced, any other to make room for it.
        $running = @(Get-Process LiveStatusTray -ErrorAction SilentlyContinue | Where-Object { -not $NoStart -or $_.Path -eq $exe })
        if ($running) { $running | Stop-Process -Force; $running | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue }

        New-Item -ItemType Directory -Force $To | Out-Null
        # Windows may hold on to the file for a moment after the app has ended.
        for ($try = 1; ; $try++) {
            try { Get-ChildItem $To -Force | Remove-Item -Recurse -Force; Copy-Item $new $exe; break }
            catch {
                if ($try -ge 30) { throw "The old version is still in use, so it was not replaced. Quit it from its icon by the clock, then try again. ($_)" }
                Start-Sleep -Milliseconds 500
            }
        }
        Write-Host "Installed in $To"
        if (-not $NoStart) {
            $link = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'Live Status Tray.lnk'))
            $link.TargetPath = $exe
            $link.WorkingDirectory = $To
            $link.Save()
            # By way of Explorer: started from here it would end with this terminal, where that ends all it started.
            Start-Process explorer.exe "`"$exe`""
            $until = (Get-Date).AddSeconds(20)
            while (-not (Get-Process LiveStatusTray -ErrorAction SilentlyContinue) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 300 }
            if (Get-Process LiveStatusTray -ErrorAction SilentlyContinue) { Write-Host 'Started. Look for the icon by the clock, or behind the ^ arrow there.' }
            else { Write-Warning 'Installed, but it did not start. Open "Live Status Tray" from the Start menu.' }
        }
    } finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
} @args
