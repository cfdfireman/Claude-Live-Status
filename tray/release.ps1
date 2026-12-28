# For the maintainer. A new version, in this order:
#   1. set <Version> in LiveStatusTray.csproj, say what is new in notes.md, commit and push
#   2. git tag tray-v<version>, and push the tag: GitHub runs all tests, builds the app and publishes it (.github/workflows/tray.yml)
#   3. run this: it writes the version and the checksum of what was published into install.ps1
#   4. commit and push install.ps1
$ErrorActionPreference = 'Stop'
$version = "$(([xml](Get-Content "$PSScriptRoot\LiveStatusTray.csproj")).Project.PropertyGroup.Version)".Trim()
$release = Invoke-RestMethod "https://api.github.com/repos/cfdfireman/Claude-Live-Status/releases/tags/tray-v$version"
$asset = $release.assets | Where-Object { $_.name -eq 'LiveStatusTray.exe' }
if ("$($asset.digest)" -notmatch '^sha256:([0-9a-f]{64})$') { throw "The release tray-v$version has no LiveStatusTray.exe with a checksum." }
$hash = $Matches[1].ToUpper()
$path = "$PSScriptRoot\install.ps1"
$text = [IO.File]::ReadAllText($path) -replace "(?m)^(\s*\`$Version = )'.*'", "`$1'$version'" -replace "(?m)^(\s*\`$Sha256 = )'.*'", "`$1'$hash'"
[IO.File]::WriteAllText($path, $text)
"Version $version, SHA256 $hash"
