<#
Rebuild only the bilingual 0.3.4 setup UI with the verified native payloads.
Pass either matching installer. Both installers must be in the same directory.
For a full source build from C++ and C#, use ..\build.ps1 instead.
This script never runs an installer or touches a game directory.
#>
param([Parameter(Mandatory=$true)][string]$Setup)
$ErrorActionPreference='Stop'
if([Environment]::Is64BitProcess){throw 'Run in 32-bit Windows PowerShell, %WINDIR%\SysWOW64\WindowsPowerShell\v1.0\powershell.exe.'}
$project=Split-Path -Parent $PSScriptRoot
$dest=Join-Path $project 'build-setup'
if(Test-Path -LiteralPath $dest){throw 'build-setup already exists. Use a clean extraction.'}
$inputFile=(Resolve-Path -LiteralPath $Setup).ProviderPath
$expected=@{CN='18F1F8DE2A50CCD41715F14840E152DD199EBCB330FBE10BEB15469DE5114A16';EN='327FA6E93B038F4E6E77C6ED701477D9723A19CA13E989E57F9072FA76D9DFC1'}
$inputs=@{}
foreach($lang in 'CN','EN'){
 $file=Join-Path (Split-Path -Parent $inputFile) ('Prototype_Modern_Compatibility_'+$lang+'_Setup.exe')
 if((Get-FileHash -LiteralPath $file).Hash -ne $expected[$lang]){throw "Supply the two original v0.3.4 installers ($lang mismatch)."}
 $inputs[$lang]=[Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes($file))
}
$assembly=$inputs.CN
$resources=[ordered]@{
 module='E49F641E32AA0C7F8C28E915D4F28BF8414E649661D3985CA355496A8EDF8994'
 startupBridge='6618C21CB7E00DBD30F372428C9D9333257493DC3D071963A28B7B69F09A50BF'
 profile='CA0645866869DCBFAF924757361F7C83FFFA7A41544809DA86DBBDC2B04AF215'
 captureRuntime='76F238F606250C87C6BEAC75DCCD35EE99070A13490555936ABB6CB64ECCE3D0'
 captureBootstrap='11A2F5344E4988ED2824F2003E995627FF7A7F201289FF9E8492CC75E1B03357'
 captureText='34FD7D051D4EB6C640C6325F2BF6ACBDD8FD26C1C4BBF11386B6B5B00C5A0316'
 captureEngine='6E8C949D69B2E1D6115F313574E744CB7F68FB76FA999DDB6C27476575AEE419'
}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$flags=@('/nologo','/target:winexe','/platform:x86','/optimize+','/utf8output','/codepage:65001',
  ('/win32manifest:'+(Join-Path $project 'installer\app.manifest')),
  '/reference:System.dll','/reference:System.Core.dll','/reference:System.Drawing.dll','/reference:System.IO.Compression.dll',
  '/reference:System.Windows.Forms.dll','/reference:System.Web.Extensions.dll')
$null=New-Item -ItemType Directory -Path $dest
foreach($id in $resources.Keys){
 $f=Join-Path $dest $id
 $src=$assembly.GetManifestResourceStream($id)
 if(!$src){throw "Missing setup input $id"}
 try{
   $stream=[IO.File]::Open($f,[IO.FileMode]::CreateNew)
   try{$src.CopyTo($stream)}finally{$stream.Dispose()}
 }finally{$src.Dispose()}
 if((Get-FileHash -LiteralPath $f).Hash -ne $resources[$id]){throw "Invalid setup input $id"}
 if($id -ne 'startupBridge'){$flags+=('/resource:'+$f+','+$id)}
}
$enHelper=Join-Path $dest 'startupBridgeEN'
$src=$inputs.EN.GetManifestResourceStream('startupBridge')
try{$stream=[IO.File]::Open($enHelper,[IO.FileMode]::CreateNew);try{$src.CopyTo($stream)}finally{$stream.Dispose()}}finally{$src.Dispose()}
if((Get-FileHash -LiteralPath $enHelper).Hash -ne '8B7A4620BF6C708286745642B6DBFDE58147D5758AFEDFBC1B15FF016EFFC681'){throw 'English helper mismatch'}
$sources=@(Get-ChildItem -LiteralPath (Join-Path $project 'installer') -Filter '*.cs' -File|Sort-Object Name|ForEach-Object FullName)
foreach($lang in 'CN','EN'){
 $target=Join-Path $dest ('Prototype_Modern_Compatibility_'+$lang+'_Setup.exe')
 $define=if($lang -eq 'EN'){'/define:PM_ENGLISH'}else{'/define:PM_CHINESE'}
 $helper=if($lang -eq "EN"){$enHelper}else{Join-Path $dest "startupBridge"}
 & $compiler @flags ("/resource:"+$helper+",startupBridge") $define "/out:$target" @sources
 if($LASTEXITCODE -ne 0){throw "$lang build failed"}
 Get-FileHash -LiteralPath $target
}
