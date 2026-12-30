param([string]$Output = "", [switch]$Test)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (!(Test-Path "$framework\csc.exe")) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
if (!$Output) { $Output = Join-Path $PSScriptRoot 'build' }
New-Item -ItemType Directory -Path $Output -Force | Out-Null
$Output = (Resolve-Path $Output).Path
$flags = @('/nologo','/codepage:65001','/platform:anycpu','/optimize+',"/lib:$framework\WPF",'/r:WindowsBase.dll','/r:System.Xaml.dll','/r:PresentationCore.dll','/r:PresentationFramework.dll','/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll')
Push-Location $PSScriptRoot
try {
    $src = @(Get-ChildItem src\*.cs | ForEach-Object { $_.FullName })
    $meta = @('/win32icon:src\freeworker.ico','/resource:src\freeworker.ink.ico,Freeworker.Ink','/resource:src\freeworker.silver.ico,Freeworker.Silver','/win32manifest:src\freeworker.manifest')
    & "$framework\csc.exe" @flags @meta '/target:winexe' "/out:$Output\freeworker.exe" @src
    if ($LASTEXITCODE) { throw "Build failed" }
    Write-Host "Built $Output\freeworker.exe"
    if ($Test) {
        foreach ($case in (Get-ChildItem tests\*Tests.cs)) {
            $name = $case.BaseName
            $dest = Join-Path $Output "$name.exe"
            & "$framework\csc.exe" @flags @meta '/target:exe' '/define:TESTING' "/out:$dest" @($src | Where-Object {$_ -notmatch '\\Program.cs$'}) $case.FullName
            if ($LASTEXITCODE) { throw "$name failed to compile" }
            & $dest --background
            if ($LASTEXITCODE) { throw "$name failed" }
        }
    }
}
finally { Pop-Location }
