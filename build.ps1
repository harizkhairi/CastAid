$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$md="$env:windir\System32\WinMetadata"
$opts=@('/nologo','/codepage:65001','/platform:x64','/optimize+',"/lib:$fw\WPF","/r:$md\Windows.Devices.winmd","/r:$md\Windows.Foundation.winmd","/r:$fw\System.Runtime.WindowsRuntime.dll",'/r:System.Threading.Tasks.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.Management.dll,System.ServiceProcess.dll,System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Drawing.dll,System.Windows.Forms.dll')
& "$fw\csc.exe" @opts /target:winexe /out:CastAid.exe /win32icon:CastAid.ico /resource:Panel.xaml,ui Engine.cs App.cs
if($LASTEXITCODE){throw 'Compilation failed'}
Write-Host 'Built CastAid.exe'

