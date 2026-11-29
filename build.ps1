$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
Push-Location -LiteralPath $PSScriptRoot
try {
    & $compiler /nologo /utf8output /optimize+ /target:winexe /platform:anycpu /out:AppLibrary.exe /win32icon:app.ico /win32manifest:app.manifest /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:Microsoft.CSharp.dll /reference:Microsoft.VisualBasic.dll Main.cs Ui.cs Dialogs.cs Preview.cs Services.cs DesktopShortcuts.cs Groups.cs GridGroups.cs GroupUi.cs AssemblyInfo.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Write-Host 'Built AppLibrary.exe (2.1.1)'
} finally { Pop-Location }
