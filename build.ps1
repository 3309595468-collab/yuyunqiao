param([switch]$Test,[switch]$Preview,[switch]$Smoke)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$build=Join-Path $PSScriptRoot build
New-Item -ItemType Directory -Force -Path $build | Out-Null
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$sdk= (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^(\S+) \[(.+)\]') { throw 'Install .NET SDK 8 or later.' }
$compiler="$($Matches[2])\$($Matches[1])\Roslyn\bincore\csc.dll"
$refs=@('mscorlib','System','System.Core','System.Xml','System.Xml.Linq','System.Web.Extensions','System.Drawing','System.Windows.Forms','Microsoft.CSharp','System.IO.Compression','System.Xaml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') | ForEach-Object {"/r:$framework\$_.dll"}
function Compile-Program([string[]] $options){
    dotnet $compiler /nologo /noconfig /nostdlib+ /optimize+ /platform:x64 /utf8output /codepage:65001 @refs @options
    if($LASTEXITCODE){throw 'Compile failed'}
}
$engine=Join-Path $build 'engine.zip'
if(!(Test-Path $engine)){
    curl.exe -fLsS --retry 3 https://github.com/syncthing/syncthing/releases/download/v2.2.0/syncthing-windows-amd64-v2.2.0.zip -o $engine
}
if((Get-FileHash $engine).Hash -ne 'b1d231de3656f3f0160f0cac88c6652da8e568827971a7b418b2c07de3184315'){throw 'Unexpected binary checksum'}
if($Test){
    Expand-Archive $engine "$build\engine" -Force
    Compile-Program @("/out:$build\test.exe",'Engine.cs','Test.cs')
    & "$build\test.exe" "$build\test-$([guid]::NewGuid())" "$build\engine\syncthing-windows-amd64-v2.2.0\syncthing.exe"
    exit $LASTEXITCODE
}
Compile-Program @("/out:$build\icon.exe",'Icon.cs')
& "$build\icon.exe" "$build\app.ico"
if($LASTEXITCODE){throw 'Icon generation failed'}
$shared=@('/target:winexe',"/win32icon:$build\app.ico",'/resource:Theme.xaml,Theme.xaml','Common.cs','Maintenance.cs')
$mode=''
if($Preview){$shared+='/define:PREVIEW';$mode='-preview'}
$client="$build\YuYunQiao$mode.exe"
$setup="$build\YuYunQiao-Setup$mode.exe"
Compile-Program ($shared+@("/out:$client",'/resource:Main.xaml,Main.xaml','Engine.cs','Client.cs'))
Compile-Program ($shared+@("/out:$setup",'/resource:Setup.xaml,Setup.xaml',"/resource:$client,YuYunQiao.exe","/resource:$engine,engine.zip",'/resource:Guide.txt,Guide.txt','Setup.cs'))
if($Smoke){
    Compile-Program @("/out:$build\Smoke.exe","Smoke.cs")
    & "$build\Smoke.exe" $build
    if($LASTEXITCODE){throw 'Smoke test failed'}
}
if($Preview){
    $p=Start-Process -WindowStyle Hidden -FilePath $setup -ArgumentList ('"'+$build+'\setup.png" "'+$build+'\sandbox"') -Wait -PassThru
    if($p.ExitCode){throw "Installer preview failed"}
    $p=Start-Process -WindowStyle Hidden -FilePath $client -ArgumentList ('"'+$build+'\client.png"') -Wait -PassThru
    if($p.ExitCode){throw "Client preview failed"}
}
