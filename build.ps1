$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
New-Item -ItemType Directory -Force build | Out-Null
function Get-VerifiedPackage($Name, $Hash, $Urls) {
    $path = Join-Path "$PSScriptRoot\build" $Name
    foreach ($url in $Urls) {
        if ((Test-Path $path) -and (Get-FileHash $path).Hash -eq $Hash) { return }
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $path -TimeoutSec 90
            if ((Get-FileHash $path).Hash -eq $Hash) { return }
        } catch { Write-Warning $_.Exception.Message }
    }
    throw "Cannot obtain verified package $Name"
}
Get-VerifiedPackage audio.zip E4A80EED41DAD794695F9C114432DE4667D20BDFA80825AA94D159708CF29217 @(
    'https://api.nuget.org/v3-flatcontainer/naudio/1.10.0/naudio.1.10.0.nupkg'
)
$wheel = 'packages/2c/c6/fa760e12a2483469e2bf5058c5faff664acf66cadb4df2ad6205b016a73d/imageio_ffmpeg-0.6.0-py3-none-win_amd64.whl'
Get-VerifiedPackage wheel.zip 02FA47C83703C37DF6BFE4896AAB339013F62BF02C5EBF2DCE6DA56AF04FFC0A @(
    "https://files.pythonhosted.org/$wheel"
    "https://pypi.tuna.tsinghua.edu.cn/$wheel"
)
$archive = [IO.Compression.ZipFile]::OpenRead("$PSScriptRoot\build\audio.zip")
try {
    [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('lib/net35/NAudio.dll'), "$PSScriptRoot\build\NAudio.dll", $true)
} finally { $archive.Dispose() }
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /utf8output /optimize+ /win32icon:src\rec.ico /platform:x64 /target:winexe /r:System.IO.Compression.dll /r:build\NAudio.dll /resource:build\NAudio.dll,audio /resource:build\wheel.zip,wheel /out:build\ScreenRecorder.exe src\main.cs
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
Get-FileHash build\ScreenRecorder.exe
