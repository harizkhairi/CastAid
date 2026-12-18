param([switch]$Inspect)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$md="$env:windir\System32\WinMetadata"
$opts=@('/nologo','/codepage:65001','/platform:x64','/optimize+',"/lib:$fw\WPF","/r:$md\Windows.Devices.winmd","/r:$md\Windows.Foundation.winmd","/r:$fw\System.Runtime.WindowsRuntime.dll",'/r:System.Threading.Tasks.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.Management.dll,System.ServiceProcess.dll,System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Drawing.dll,System.Windows.Forms.dll')
& "$fw\csc.exe" @opts /target:exe /out:Checks.exe Engine.cs Check.cs
if($LASTEXITCODE){throw "Check compilation failed"}
if($Inspect){ & .\Checks.exe --inspect }else{ & .\Checks.exe }
if($LASTEXITCODE){throw "Checks failed"}
}finally{Pop-Location}
