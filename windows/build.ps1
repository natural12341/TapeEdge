param([string]$Destination = (Join-Path $PSScriptRoot 'bin'),[switch]$Verify)
$ErrorActionPreference = 'Stop'
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Runtime.WindowsRuntime','System.Threading.Tasks','System.Collections') | ForEach-Object { "/r:$net\$_.dll" }
$refs += @('Media','Foundation','Storage','Graphics') | ForEach-Object { "/r:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
$common = @('/nologo','/r:System.Web.Extensions.dll','/codepage:65001','/optimize+','/platform:x64','/warnaserror+')
$source = @('Music.cs','Codex.cs','Surface.cs','Draw.cs','Edge.cs') | ForEach-Object {Join-Path $PSScriptRoot $_}
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
if($Verify){$source+= "$PSScriptRoot\Audit.cs"; $common+='/define:CHECK'; $app='Verify';$target='exe'}else{$app='TapeEdge';$target='winexe'}
& "$net\csc.exe" @common "/target:$target" "/out:$Destination\$app.exe" "/win32icon:$PSScriptRoot\Edge.ico" @refs @source
if ($LASTEXITCODE) {throw 'Build failed'}
