$ErrorActionPreference = "Stop"
$dir = "C:\Users\35897\.nuget\packages\microsoft.windowsappsdk.winui\2.2.1\tools\net472\zh-CN"
New-Item -ItemType Directory -Force -Path $dir | Out-Null

# Create the resource file with System.Resources.ResourceWriter
Add-Type -AssemblyName "System.Resources.Writer"
$resxPath = "$dir\temp.resources"
$writer = [System.Resources.ResourceWriter]::new($resxPath)
$writer.AddResource("DummyResource", "DummyValue")
$writer.Generate()
$writer.Close()

# Create satellite assembly using AssemblyBuilder
$asmName = New-Object System.Reflection.AssemblyName("Microsoft.UI.Xaml.Markup.Compiler.resources")
$asmName.CultureInfo = [System.Globalization.CultureInfo]::GetCultureInfo("zh-CN")

$domain = [System.AppDomain]::CurrentDomain
$asmBuilder = $domain.DefineDynamicAssembly($asmName, [System.Reflection.Emit.AssemblyBuilderAccess]::Save, $dir)

# Define a module
$modBuilder = $asmBuilder.DefineDynamicModule("MainModule", "Microsoft.UI.Xaml.Markup.Compiler.resources.dll")

# We can't easily embed resources with DefineDynamicAssembly in Save mode...
# Let's try a different approach: use csc directly with embedded resource

$cscPath = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $cscPath)) {
    $cscPath = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}

$sourcePath = "$dir\DummySatellite.cs"
@"
using System.Reflection;
[assembly: AssemblyCulture("zh-CN")]
[assembly: NeutralResourcesLanguage("en")]
public class DummySatelliteClass {}
"@ | Set-Content $sourcePath -Encoding UTF8

# Compile satellite assembly with embedded resource
$outDll = "$dir\Microsoft.UI.Xaml.Markup.Compiler.resources.dll"
& $cscPath /target:library /out:$outDll /resource:"$resxPath,Microsoft.UI.Xaml.Markup.Compiler.ErrorMessages.resources" $sourcePath 2>&1 | Out-File "$dir\csc_output.txt" -Encoding UTF8

$exitCode = $LASTEXITCODE
Write-Output "csc exit code: $exitCode"

if ($exitCode -eq 0) {
    Write-Output "SUCCESS: Satellite assembly created"
    if (Test-Path $outDll) {
        $fileInfo = Get-Item $outDll
        Write-Output "File size: $($fileInfo.Length) bytes"
    }
} else {
    Write-Output "FAILED"
    Get-Content "$dir\csc_output.txt"
}
