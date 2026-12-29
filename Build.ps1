$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = "PresentationFramework","PresentationCore","WindowsBase" | ForEach-Object { "/r:$net\WPF\$_.dll" }
& "$net\csc.exe" /utf8output /nologo /r:System.Xaml.dll /target:winexe /platform:x64 /optimize+ /win32icon:icon.ico /resource:Neon.png,Neon.png @refs /out:GDTimer.exe GDTimer.cs Neon.cs
if ($LASTEXITCODE) {throw "Build failed"}
