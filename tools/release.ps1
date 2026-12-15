param([string]$Version = "0.0.3.2")
$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

# ⚠️ ЗАМЕНИ на свои GitHub-логин и репозиторий!
$user = "<FoplikFomk>"
$repo = "<BallRicoshet>"

dotnet publish "$repoRoot\BallRicoshet.Desktop\BallRicoshet.Desktop.csproj" -c Release
$publish = "$repoRoot\BallRicoshet.Desktop\bin\Release\net8.0\win-x64\publish"

$baseUrl = "https://github.com/$user/$repo/releases/download/v$Version/"
& "$PSScriptRoot\make_manifest.ps1" -PublishDir $publish -Version $Version -BaseUrl $baseUrl

$files = Get-ChildItem $publish -File -Recurse | ForEach-Object { $_.FullName }
gh release create "v$Version" @files --title "v$Version" --notes "BallRicoshet v$Version"