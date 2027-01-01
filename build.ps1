$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$framework\WPF\$_.dll" }
$files = Get-ChildItem .\src\*.cs | ForEach-Object FullName
if (!(Test-Path .\portable)) {New-Item -ItemType Directory .\portable | Out-Null}
if (!(Test-Path .\checks)) {New-Item -ItemType Directory .\checks | Out-Null}
$icon=@()
if(Test-Path .\star.ico){$icon=@('/win32icon:star.ico')}
& "$framework\csc.exe" /nologo /optimize+ /target:winexe /out:portable\Starbell.exe /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll $refs $icon $files
if($LASTEXITCODE -ne 0){throw "Compile failed"}


