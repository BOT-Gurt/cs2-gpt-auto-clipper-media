param([switch]$DownloadRuntime,[switch]$Test,[string]$OutputDirectory="",[string]$FFmpegPath="")
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$dist=if($OutputDirectory){[IO.Path]::GetFullPath($OutputDirectory)}else{Join-Path $root 'dist'}
$cache=Join-Path $root '.cache'
New-Item -ItemType Directory -Force $dist,$cache | Out-Null
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not(Test-Path $compiler)){throw 'The .NET Framework 4.8 compiler is required.'}
if($DownloadRuntime -and -not(Test-Path (Join-Path $dist 'runtime\obs.dll')) -and -not(Test-Path (Join-Path $dist 'runtime\bin\64bit\obs.dll'))){
    $zip=Join-Path $cache 'obs.zip'
    if(-not(Test-Path $zip)){Invoke-WebRequest 'https://github.com/obsproject/obs-studio/releases/download/33.0.2/OBS-Studio-33.0.2-Windows-x64.zip' -OutFile $zip}
    $expected='FCFDB3E4568E45C519AC2171905F76EDD0CE9777AEA9D0B09DC33A1FC76948C5'
    if((Get-FileHash $zip -Algorithm SHA256).Hash -ne $expected){throw 'OBS runtime checksum mismatch.'}
    Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $dist 'runtime') -Force
}
$ffmpeg=Join-Path $dist 'ffmpeg.exe'
if($FFmpegPath){$ffmpegSource=(Resolve-Path -LiteralPath $FFmpegPath).Path;Copy-Item -LiteralPath $ffmpegSource -Destination $ffmpeg -Force}
elseif(-not(Test-Path $ffmpeg)){$ffmpegCommand=Get-Command ffmpeg.exe -ErrorAction SilentlyContinue;if($ffmpegCommand){Copy-Item -LiteralPath $ffmpegCommand.Source -Destination $ffmpeg -Force}}
$sources=@(Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object FullName)
foreach($helper in @('obs-nvenc-test.exe','obs-ffmpeg-mux.exe')){
    $path=Join-Path $dist "runtime\bin\64bit\$helper"
    if(Test-Path $path){Copy-Item -LiteralPath $path -Destination (Join-Path $dist $helper) -Force}
}
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /debug:pdbonly "/out:$dist\CS2 RoundClip.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll $sources
if($LASTEXITCODE -ne 0){throw 'Build failed.'}
Copy-Item (Join-Path $root 'README.md') $dist -ErrorAction SilentlyContinue
if($Test){
    & $compiler /nologo /codepage:65001 /target:exe /platform:x64 "/out:$dist\RoundClip.Tests.exe" /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll (Join-Path $root 'src\Settings.cs') (Join-Path $root 'src\RoundTracker.cs') (Join-Path $root 'src\GameIntegration.cs') (Join-Path $root 'src\Native.cs') (Join-Path $root 'src\AlertGate.cs') (Join-Path $root 'src\ClipFiles.cs') (Join-Path $root 'src\KillRecovery.cs') (Join-Path $root 'tests\RoundTrackerTests.cs')
    if($LASTEXITCODE -ne 0){throw 'Test build failed.'}
    & "$dist\RoundClip.Tests.exe"
    if($LASTEXITCODE -ne 0){throw 'Tests failed.'}
}
Write-Output "Built: $dist\CS2 RoundClip.exe"
