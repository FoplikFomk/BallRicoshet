param([string]$PublishDir, [string]$Version, [string]$BaseUrl)
$root = (Resolve-Path $PublishDir).Path
$files = Get-ChildItem -Recurse -File $root |
         Where-Object { $_.Name -ne 'version.json' -and $_.Name -notlike '*.pdb' }
$list = foreach ($f in $files) {
  $rel = $f.FullName.Substring($root.Length + 1).Replace('\','/')
  [ordered]@{
    path = $rel
    hash = (Get-FileHash $f.FullName -Algorithm SHA256).Hash.ToLower()
    size = $f.Length
    url  = "$BaseUrl$rel"
  }
}
[ordered]@{ version = $Version; files = @($list) } |
  ConvertTo-Json -Depth 6 |
  Set-Content (Join-Path $root 'version.json') -Encoding UTF8