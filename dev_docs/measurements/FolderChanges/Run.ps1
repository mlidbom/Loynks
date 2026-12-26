# Builds Loynks as it was at a commit, with a measurement around each update of the index, and measures what the updates
# cost when files, folders and worktrees change in a disposable clone of the source. To get a large index, it also watches
# the folders listed in the file, and only reads those. Everything it writes stays in the directory.
param(
   [Parameter(Mandatory)][string]$Directory,
   [Parameter(Mandatory)][string]$Commit,
   [Parameter(Mandatory)][string]$Source,
   [Parameter(Mandatory)][string]$WatchedFolders,
   [int]$Repetitions = 2,
   [int]$IgnoredFiles = 0,
   [string]$ProfileTo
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

function Replace-Once([string]$Before, [string]$After) {
   $path = "$copy\src\Loynks\Indexing\FolderIndex.cs"
   $code = Get-Content -Raw -LiteralPath $path
   if ([regex]::Count($code, [regex]::Escape($Before)) -ne 1) { throw "Expected '$Before' once in FolderIndex.cs at $hash." }
   $code.Replace($Before, $After) | Set-Content -LiteralPath $path
}

if (!(Test-Path -LiteralPath $copy)) {
   [void][IO.Directory]::CreateDirectory($copy)
   git -C $repo archive --output "$copy.zip" $hash src/Loynks src/Loynks.Git Directory.Build.props Directory.Packages.props NuGet.Config global.json .editorconfig README.md
   Expand-Archive -LiteralPath "$copy.zip" -DestinationPath $copy
   Copy-Item -LiteralPath "$PSScriptRoot\UpdateLog.cs" -Destination "$copy\src\Loynks"
   Replace-Once 'var previous = _current;' 'using var measurement = UpdateLog.Measure(); var previous = _current;'
   Replace-Once 'await Task.Delay(_config.UpdateInterval, _stopping)' 'await UpdateLog.WaitForChangeAsync(_stopping)'
   Replace-Once 'void RecordChange(string path) =>' 'void RecordChange(string path) { if (UpdateLog.Includes(path)) RecordMeasuredChange(path); } void RecordMeasuredChange(string path) =>'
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
      <Compile Include="$PSScriptRoot\FolderTrial.cs;$PSScriptRoot\..\WorktreeDeletion\BuiltWorktrees.cs" />
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$trial\Trial.csproj"
dotnet build -maxCpuCount:8 -lowPriority "$trial\Trial.csproj" -c Release --nologo -v:q
$run = @("$trial\bin\Release\net11.0\Trial.exe", $base, $hash, (Resolve-Path -LiteralPath $Source).Path, $Repetitions, $IgnoredFiles, (Resolve-Path -LiteralPath $WatchedFolders).Path)
if ($ProfileTo) {
   $profiler = Get-ChildItem "$env:LOCALAPPDATA\JetBrains\Installations\dotTrace*\ConsoleProfiler.exe" | Sort-Object LastWriteTime | Select-Object -Last 1
   & $profiler.FullName start --profiling-type=Sampling --time-measurement=ThreadTime --save-to=$ProfileTo --overwrite --no-check-for-updates --timeout=15m -- @run
}
else { & $run[0] $run[1..($run.Count - 1)] | Tee-Object -FilePath "$base\samples.jsonl" -Append }
