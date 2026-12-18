param([switch]$Test, [switch]$Live)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $sdk = dotnet --list-sdks | Select-Object -Last 1
    if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'A .NET SDK with Roslyn is required.' }
    $compiler = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    $refs = 'mscorlib','System','System.Core','System.Xaml','System.Xml','System.Drawing',
            'System.Windows.Forms','System.Web.Extensions','Microsoft.CSharp',
            'WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework'
    $options = @('/nologo','/noconfig','/nostdlib+','/langversion:7.3','/codepage:65001',
                 '/optimize+','/deterministic+','/platform:x64','/win32manifest:src/app.manifest',
                 '/win32icon:assets/Recall.ico','/resource:assets/Recall.png,Recall.png',
                 '/resource:assets/Recall.ico,Recall.ico','/resource:src/Theme.xaml,Theme.xaml')
    $options += $refs | ForEach-Object { "/reference:$framework\$_.dll" }
    $sources = Get-ChildItem -LiteralPath src -Filter '*.cs' | ForEach-Object { $_.FullName }
    if ($Test -or $Live) {
        New-Item -ItemType Directory -Force -Path artifacts | Out-Null
        dotnet $compiler @options /target:exe /main:Recall.Checks /out:artifacts/Checks.exe @sources tests/Checks.cs tests/Live.cs
        if ($LASTEXITCODE) { throw 'Test build failed.' }
        if ($Live) { & .\artifacts\Checks.exe --live } else { & .\artifacts\Checks.exe }
        if ($LASTEXITCODE) { throw 'Checks failed.' }
    } else {
        New-Item -ItemType Directory -Force -Path dist | Out-Null
        dotnet $compiler @options /target:winexe /out:dist/Recall.exe @sources
        if ($LASTEXITCODE) { throw 'Build failed. Please exit any running copy of Recall.' }
        Copy-Item -LiteralPath LICENSE,NOTICE.txt -Destination dist
        Copy-Item -LiteralPath '使用说明.md' -Destination dist
        Write-Host "Built $PSScriptRoot\dist\Recall.exe"
    }
} finally {
    Pop-Location
}
