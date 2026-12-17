param(
   [Parameter(Mandatory)][string]$Directory,
   [Parameter(Mandatory)][ValidateSet("startup", "edits", "transcript", "cache", "build")][string]$Mode,
   [int]$Passes = 3
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (-not $base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase) -or
    -not (Test-Path -LiteralPath "$base\data\w3\study\Order.cs")) { throw 'Run Prepare.ps1 first.' }

$env:GIT_CONFIG_GLOBAL = Join-Path $base 'gitconfig'
$env:GIT_CONFIG_NOSYSTEM = '1'
$env:DOTNET_PROCESSOR_COUNT = '4'
$library = (Resolve-Path -LiteralPath "$PSScriptRoot\..\..\..\src\Loynks\Loynks.csproj").Path
$probe = [IO.Directory]::CreateDirectory("$base\probe").FullName
@"
<Project Sdk="Microsoft.NET.Sdk">
   <PropertyGroup>
      <TargetFramework>net11.0</TargetFramework>
      <OutputType>Exe</OutputType>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
   </PropertyGroup>
   <ItemGroup>
      <ProjectReference Include="$library" />
      <Compile Include="$PSScriptRoot\*.cs" />
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$probe\Measure.csproj"
dotnet build -maxCpuCount:8 -lowPriority "$probe\Measure.csproj" -c Release --nologo -v:q
if ($Mode -eq 'build') { return }
$app = "$probe\bin\Release\net11.0\Measure.exe"
$output = Join-Path $base "$Mode.jsonl"

function Invoke-LoynksMeasurement([int]$Count, [int]$Pass) {
   & $app $base $Mode $Count $Pass | Tee-Object -FilePath $output -Append
}
if ($Mode -in 'startup', 'cache') {
   foreach ($pass in 1..$Passes) {
      foreach ($offset in 0..3) {
         $count = (($pass + $offset - 1) % 4) + 1
         if ($Mode -eq 'cache') {
            $pair = [guid]::NewGuid().ToString('N')
            foreach ($state in 'empty', 'restart') {
               & $app $base $state $count $pass $pair | Tee-Object -FilePath $output -Append
            }
         } else {
            Invoke-LoynksMeasurement $count $pass
         }
      }
   }
} else {
   Invoke-LoynksMeasurement 4 1
}
