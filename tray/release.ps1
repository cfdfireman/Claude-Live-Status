# For the maintainer: builds the app into tray/dist and writes its version and checksum into install.ps1. Publishes nothing.
# Needs the .NET 11 SDK. Set <Version> in LiveStatusTray.csproj first. Then, in this order:
#   gh release create tray-v<version> tray/dist/LiveStatusTray.exe --title "Live Status Tray <version>"
#   commit and push install.ps1
$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content "$PSScriptRoot\LiveStatusTray.csproj")).Project.PropertyGroup.Version
dotnet publish "$PSScriptRoot\LiveStatusTray.csproj" -c Release -o "$PSScriptRoot\dist" --nologo
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
$hash = (Get-FileHash "$PSScriptRoot\dist\LiveStatusTray.exe" -Algorithm SHA256).Hash
$path = "$PSScriptRoot\install.ps1"
$text = [IO.File]::ReadAllText($path) -replace "(?m)^(\s*\`$Version = )'.*'", "`$1'$version'" -replace "(?m)^(\s*\`$Sha256 = )'.*'", "`$1'$hash'"
[IO.File]::WriteAllText($path, $text)
"Version $version, SHA256 $hash"
