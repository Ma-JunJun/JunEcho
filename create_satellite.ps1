$dir = "C:\Users\35897\.nuget\packages\microsoft.windowsappsdk.winui\2.2.1\tools\net472\zh-CN"
New-Item -ItemType Directory -Force -Path $dir | Out-Null

$code = @"
using System.Reflection;
using System.Resources;
[assembly: AssemblyCulture("zh-CN")]
[assembly: NeutralResourcesLanguage("en")]
public class DummyClass { }
"@

Add-Type -TypeDefinition $code -OutputAssembly "$dir\Microsoft.UI.Xaml.Markup.Compiler.resources.dll" -ReferencedAssemblies "System.Resources.Writer"
Write-Output "Created satellite assembly at $dir"
