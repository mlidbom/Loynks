param(
   [Parameter(Mandatory)][string]$Directory,
   [Parameter(Mandatory)][string]$Main,
   [Parameter(Mandatory)][string]$Worktrees,
   [Parameter(Mandatory)][string]$Version,
   [Parameter(Mandatory)][string]$Pass,
   [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (!$base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Use an isolated directory under TEMP.' }
if ($Version -notmatch '^\d+\.\d+\.\d+[-.\w]*$') { throw 'Invalid version' }
$dir = [IO.Directory]::CreateDirectory((Join-Path $base $Version)).FullName
$app = Join-Path $dir 'bin/Release/net11.0/Trial.dll'
if ($BuildOnly -or !(Test-Path -LiteralPath $app)) {
   $local = if ($Version -eq '0.2.0-alpha') { 'https://nuget.deskmancer.com/index.json' } else { "$base/feed" }
   @"
<configuration>
   <packageSources>
      <clear />
      <add key="nuget" value="https://api.nuget.org/v3/index.json"/>
      <add key="shared" value="https://nuget.deskmancer.com/index.json"/>
      <add key="trial" value="$local"/>
   </packageSources>
   <packageSourceMapping>
      <clear />
      <packageSource key="nuget"><package pattern="*"/><package pattern="Compze.*"/></packageSource>
      <packageSource key="shared"><package pattern="Compze.*"/></packageSource>
      <packageSource key="trial"><package pattern="Loynks"/></packageSource>
   </packageSourceMapping>
</configuration>
"@ | Set-Content -LiteralPath "$dir/NuGet.Config"
   @"
<Project Sdk="Microsoft.NET.Sdk">
   <PropertyGroup>
      <TargetFramework>net11.0</TargetFramework>
      <OutputType>Exe</OutputType>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
   </PropertyGroup>
   <ItemGroup>
      <PackageReference Include="Loynks" Version="[$Version]" />
      <PackageReference Include="Avalonia.Desktop" Version="12.1.5" />
      <PackageReference Include="Avalonia.Themes.Fluent" Version="12.1.5" />
      <Compile Include="$PSScriptRoot/WindowTrial.cs" />
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$dir/Trial.csproj"
   dotnet build -maxCpuCount:8 -lowPriority "$dir/Trial.csproj" -c Release --nologo -v:q -warnaserror
}
if ($BuildOnly) { return }
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
try {
   $env:TEMP = $env:TMP = [IO.Directory]::CreateDirectory("$dir/cache").FullName
   $result = Join-Path $dir ("trial-" + [guid]::NewGuid().ToString('N') + '.json')
   python -I "$PSScriptRoot/TrialDesktop.py" (Get-Command dotnet.exe).Source $app $Version $Pass $Main $Worktrees $result
   Get-Content -LiteralPath $result | Tee-Object -FilePath "$base/samples.jsonl" -Append
} finally {
   $env:TEMP = $oldTemp
   $env:TMP = $oldTmp
}
