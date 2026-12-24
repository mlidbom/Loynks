# Builds Loynks as it was at a commit once per size of buffer, and counts what each loses during the same bursts of
# deletions. Everything it writes stays in the directory.
param(
   [Parameter(Mandatory)][string]$Directory,
   [string]$Commit = 'HEAD',
   [int[]]$Kilobytes = @(64, 256, 1024),
   [int]$Repeats = 3,
   [int]$Folders = 2500,
   [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (!$base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Use a fresh directory under TEMP.' }
$repo = (Resolve-Path "$PSScriptRoot/../../..").Path

function Build-Program([string]$Folder, [string]$Output, [string]$Source, [string]$Reference) {
   @"
<Project Sdk="Microsoft.NET.Sdk">
   <PropertyGroup>
      <TargetFramework>net11.0</TargetFramework>
      <OutputType>Exe</OutputType>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
      <AnalysisLevel>none</AnalysisLevel>
      <OutDir>$Output\</OutDir>
   </PropertyGroup>
   <ItemGroup>
      <Compile Include="$PSScriptRoot\$Source.cs" />
      $Reference
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$Folder\$Source.csproj"
   dotnet build -maxCpuCount:8 -lowPriority "$Folder\$Source.csproj" -c Release --nologo -v:q | Out-Host
   "$Output\$Source.exe"
}

function Edit-Once([string]$Text, [string]$Pattern, [string]$Replacement) {
   if ([regex]::Count($Text, $Pattern) -ne 1) { throw "Expected '$Pattern' once in WindowsDirectoryChanges.cs." }
   [regex]::Replace($Text, $Pattern, $Replacement)
}

$programs = foreach ($size in $Kilobytes) {
   $copy = "$base\loynks-$size"
   if (!(Test-Path -LiteralPath $copy)) {
      git -C $repo archive --output "$copy.zip" $Commit src/Loynks src/Loynks.Git Directory.Build.props Directory.Packages.props NuGet.Config global.json .editorconfig README.md
      Expand-Archive -LiteralPath "$copy.zip" -DestinationPath $copy
      Copy-Item -LiteralPath "$PSScriptRoot\ReadLog.cs" -Destination "$copy\src\Loynks"
      $file = "$copy\src\Loynks\Indexing\Watching\WindowsDirectoryChanges.cs"
      $source = Get-Content -Raw -LiteralPath $file
      $source = Edit-Once $source 'const int BufferSize = [^;]+;' "const int BufferSize = $size * 1024;"
      $source = Edit-Once $source '(?=if \(result == NotifyEnumDir \|\| length == 0\))' 'ReadLog.Add(length, result == NotifyEnumDir || length == 0); '
      $source | Set-Content -LiteralPath $file
   }
   $folder = [IO.Directory]::CreateDirectory("$copy\Trial").FullName
   Build-Program $folder "$base\programs\$size KB" 'Watch' '<ProjectReference Include="..\src\Loynks\Loynks.csproj" />'
}
$folder = [IO.Directory]::CreateDirectory("$base\bursts").FullName
$bursts = Build-Program $folder "$base\programs\bursts" 'Bursts' ''
if ($BuildOnly) { return }
& $bursts $base $Repeats $Folders @programs | Tee-Object -FilePath "$base\samples.jsonl" -Append
