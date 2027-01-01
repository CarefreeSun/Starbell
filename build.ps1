param([switch]$Standalone)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('PresentationCore','PresentationFramework','WindowsBase') | ForEach-Object { "/r:$framework\WPF\$_.dll" }
$files = Get-ChildItem .\src\*.cs | ForEach-Object FullName
if (!(Test-Path .\portable)) {New-Item -ItemType Directory .\portable | Out-Null}
if (!(Test-Path .\checks)) {New-Item -ItemType Directory .\checks | Out-Null}
$icon=@()
if(Test-Path .\star.ico){$icon=@('/win32icon:star.ico')}
$output='portable\Starbell.exe'
$resources=@()
if ($Standalone) {
    $output='dist\Starbell.exe'
    if (!(Test-Path .\dist)) {New-Item -ItemType Directory .\dist | Out-Null}
    $resources += '/define:STANDALONE'
    # Only bundle the shipped poses. Never enumerate custom art or data.
    foreach ($skin in 'original','spring','afterflare') {
        foreach ($pose in '','-sleep','-wave','-special','-walk','-turn') {
            if (($skin -eq 'original' -and $pose -eq '-wave') -or
                ($skin -eq 'afterflare' -and $pose -eq '-sleep')) {continue}
            $name="$skin$pose.png"
            $resources += "/resource:portable\art\$name,Starbell.Art.$name"
        }
    }
}
& "$framework\csc.exe" /nologo /optimize+ /target:winexe "/out:$output" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll $refs $icon $resources $files
if($LASTEXITCODE -ne 0){throw "Compile failed"}


