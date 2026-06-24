$ErrorActionPreference = "Stop"
$dir = "C:\Users\35897\.nuget\packages\microsoft.windowsappsdk.winui\2.2.1\tools\net472\zh-CN"
New-Item -ItemType Directory -Force -Path $dir | Out-Null

# Use System.Resources.ResourceWriter to create a .resources file
Add-Type -AssemblyName "System.Resources.Writer"
$resxPath = "$dir\temp.resources"
$writer = [System.Resources.ResourceWriter]::new($resxPath)
$writer.AddResource("DummyKey", "DummyValue")
$writer.Generate()
$writer.Close()

Write-Output "Created .resources file"

# Now use csc to compile a proper satellite assembly with embedded resource
$cscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $cscPath)) {
    $cscPath = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$sourceCode = @"
using System.Reflection;
using System.Resources;
[assembly: AssemblyCulture("zh-CN")]
[assembly: NeutralResourcesLanguage("en")]
[assembly: AssemblyVersion("1.0.0.0")]
public class DummyClassForSatellite { }
"@

$sourceFile = "$dir\satellite_source.cs"
Set-Content -Path $sourceFile -Value $sourceCode -Encoding UTF8

& $cscPath /target:library /out:"$dir\Microsoft.UI.Xaml.Markup.Compiler.resources.dll" /resource:"$resxPath,Microsoft.UI.Xaml.Markup.Compiler.ErrorMessages.resources" /reference:"System.Resources.Writer.dll" "$sourceFile" 2>&1 | Out-File "$dir\csc_output.txt" -Encoding UTF8

if ($LASTEXITCODE -eq 0) {
    Write-Output "Satellite assembly created successfully"
} else {
    Write-Output "csc failed with exit code: $LASTEXITCODE"
    Get-Content "$dir\csc_output.txt"
}
