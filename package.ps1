$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
Push-Location -LiteralPath $PSScriptRoot
try {
    $asset='codex-app-server-x86_64-pc-windows-msvc.exe'
    $url="https://github.com/openai/codex/releases/download/rust-v0.179.0/$asset.zip"
    $sha='b4f83604a78a086d8f1d0eede5c8e13126be79337b2b2a660a5742770a39b6df'
    $out=Join-Path $PSScriptRoot 'dist'
    $stage=Join-Path $out ('stage-'+[guid]::NewGuid().ToString('N'))
    $runtime=Join-Path $stage 'runtime'
    $null=New-Item -Path $runtime -ItemType Directory -Force
    $cache=Join-Path $out "$asset.zip"
    if(!(Test-Path -LiteralPath $cache) -or (Get-FileHash -LiteralPath $cache -Algorithm SHA256).Hash -ne $sha){
        Invoke-WebRequest -Uri $url -OutFile $cache -UseBasicParsing -TimeoutSec 600
    }
    if((Get-FileHash -LiteralPath $cache -Algorithm SHA256).Hash -ne $sha){throw 'Codex SHA-256 mismatch'}
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $inputZip=[IO.Compression.ZipFile]::OpenRead($cache)
    try {
        $entry=$inputZip.GetEntry($asset)
        if(!$entry){throw 'Missing Codex executable'}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $runtime 'codex-app-server.exe'))
    } finally {$inputZip.Dispose()}
    & "$PSScriptRoot\build.ps1" -OutputName (Join-Path $stage 'gpt账号管理.exe')
    Copy-Item -LiteralPath 'third-party\codex\LICENSE','third-party\codex\NOTICE' -Destination $runtime
    Copy-Item -LiteralPath 'README.md','LICENSE','PRIVACY.md' -Destination $stage
    $name='gpt-account-manager-v1.2.0-windows-x64.zip'
    $package=Join-Path $out $name
    $tmp=Join-Path $out ('archive-'+[guid]::NewGuid().ToString('N')+'.zip')
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$tmp,[IO.Compression.CompressionLevel]::Optimal,$false,[Text.Encoding]::UTF8)
    Move-Item -LiteralPath $tmp -Destination $package -Force
    $digest=(Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$out\SHA256SUMS.txt" -Value "$digest  $name" -Encoding ascii
    Write-Output $package
    Write-Output $digest
} finally {Pop-Location}
