# Builds Loynks as it was at a commit, with a timer around each update of the index, and measures what the index does
# while a built worktree of a clone of the source is deleted. Everything it writes stays in the directory.
param(
   [Parameter(Mandatory)][string]$Directory,
   [Parameter(Mandatory)][string]$Commit,
   [Parameter(Mandatory)][string]$Source,
   [int]$Kept = 6,
   [int]$IgnoredFiles = 75000,
   [int]$WindowSeconds = 75
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (!$base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Use a fresh directory under TEMP.' }
# Git must neither run the user's hooks nor refuse the long paths of the clone.
"[core]`n   longpaths = true" | Set-Content -LiteralPath "$base\gitconfig"
$env:GIT_CONFIG_GLOBAL = "$base\gitconfig"
$env:GIT_CONFIG_NOSYSTEM = '1'
$repo = (Resolve-Path "$PSScriptRoot/../../..").Path
$hash = git -C $repo rev-parse --short $Commit
$copy = "$base\loynks-$hash"

function Add-Call([string]$File, [string]$Before, [string]$Call) {
   $path = "$copy\src\Loynks\Indexing\$File"
   $source = Get-Content -Raw -LiteralPath $path
   if ([regex]::Count($source, [regex]::Escape($Before)) -ne 1) { throw "Expected '$Before' once in $File at $hash." }
   $source.Replace($Before, "$Call $Before") | Set-Content -LiteralPath $path
}

if (!(Test-Path -LiteralPath $copy)) {
   [void][IO.Directory]::CreateDirectory($copy)
   git -C $repo archive --output "$copy.zip" $hash src/Loynks src/Loynks.Git Directory.Build.props Directory.Packages.props NuGet.Config global.json .editorconfig README.md
   Expand-Archive -LiteralPath "$copy.zip" -DestinationPath $copy
   Copy-Item -LiteralPath "$PSScriptRoot\UpdateLog.cs" -Destination "$copy\src\Loynks"
   Add-Call 'FolderIndex.cs' 'var previous = _current;' 'using var timing = UpdateLog.Time();'
   Add-Call 'Watching\WindowsDirectoryChanges.cs' 'if (result == NotifyEnumDir || length == 0)' 'UpdateLog.AddRead(length, result == NotifyEnumDir || length == 0);'
}
$trial = [IO.Directory]::CreateDirectory("$copy\Trial").FullName
@"
<Project Sdk="Microsoft.NET.Sdk">
   <PropertyGroup>
      <OutputType>Exe</OutputType>
      <AnalysisLevel>none</AnalysisLevel>
   </PropertyGroup>
   <ItemGroup>
      <ProjectReference Include="..\src\Loynks\Loynks.csproj" />
      <Compile Include="$PSScriptRoot\DeletionTrial.cs;$PSScriptRoot\BuiltWorktrees.cs" />
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$trial\Trial.csproj"
dotnet build -maxCpuCount:8 -lowPriority "$trial\Trial.csproj" -c Release --nologo -v:q
& "$trial\bin\Release\net11.0\Trial.exe" $base $hash (Resolve-Path -LiteralPath $Source).Path $Kept $IgnoredFiles $WindowSeconds | Tee-Object -FilePath "$base\samples.jsonl" -Append
