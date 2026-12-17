# Fresh generated checkouts and probe output stay under TEMP.
param(
   [Parameter(Mandatory)][string]$Directory,
   [Parameter(Mandatory)][ValidateSet("released", "candidate")][string]$Library,
   [Parameter(Mandatory)][ValidateSet("replay", "single", "overlap", "compile")][string]$Mode
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (!$base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Use a fresh directory under TEMP.' }
$probe = [IO.Directory]::CreateDirectory("$base\$Library").FullName
$repo = (Resolve-Path "$PSScriptRoot/../../..").Path
$reference = if ($Library -eq "released") {
   '<PackageReference Include="Loynks" Version="[0.1.0-alpha]" />'
} else {
   "<ProjectReference Include='$repo\src\Loynks\Loynks.csproj' />"
}
@"
<Project Sdk="Microsoft.NET.Sdk">
   <PropertyGroup>
      <TargetFramework>net11.0</TargetFramework>
      <OutputType>Exe</OutputType>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
   </PropertyGroup>
   <ItemGroup>
      $reference
      <Compile Include="$PSScriptRoot\*.cs" />
      <Compile Include="$PSScriptRoot\..\LiveIndex\ProcessIo.cs" />
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$probe\Probe.csproj"
$config = (Get-Content -Raw "$repo/NuGet.Config").Replace('<package pattern="Compze.*" />', '<package pattern="Compze.*" /><package pattern="Loynks" />')
$config | Set-Content -LiteralPath "$probe\NuGet.Config"
dotnet build -maxCpuCount:8 -lowPriority "$probe\Probe.csproj" -c Release --nologo -v:q
if ($Mode -eq "compile") { return }
& "$probe\bin\Release\net11.0\Probe.exe" $base $Library $Mode | Tee-Object -FilePath "$base/$Library-$Mode.jsonl" -Append
