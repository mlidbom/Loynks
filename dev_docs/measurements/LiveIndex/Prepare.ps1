# Run in a freshly created measurement directory. All Git operations after
# cloning are on the copy, including the detached checkouts and nested repositories.
param([Parameter(Mandatory)][string]$Source, [Parameter(Mandatory)][string]$Directory)
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (-not $base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase) -or
    (Get-ChildItem -LiteralPath $base -Force)) { throw 'Use an empty directory under TEMP.' }
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:GIT_CONFIG_NOSYSTEM = '1'
$env:GIT_CONFIG_GLOBAL = Join-Path $base 'gitconfig'
@'
[core]
    longpaths = true
    autocrlf = false
    symlinks = false
[gc]
    auto = 0
'@ | Set-Content -LiteralPath $env:GIT_CONFIG_GLOBAL -Encoding utf8NoBOM
$revisions = '969119b49da085de61f4cd9409c6409e3fb718f4','6090e743800b2562cb4ad7d32e9ecd30687cf7d0','718e1360d8183be9988d1cb044eae3d8dc695f99','917858e1abd674930a48d60324ea4a1ec2d7cb55'
$workspace = (New-Item -ItemType Directory -Path (Join-Path $base 'data')).FullName
$first = Join-Path $workspace 'w0'
git clone -q --local --no-hardlinks --no-checkout --no-tags -- $Source $first
git -C $first config core.symlinks false
git -C $first config core.longpaths true
git -C $first checkout --quiet --detach $revisions[0]
function Write-StudyFile([string]$Relative, [string]$Content) {
   $file = Join-Path $root $Relative
   [void][IO.Directory]::CreateDirectory((Split-Path -Parent $file))
   [IO.File]::WriteAllText($file, $Content)
}
foreach($i in 0..3) {
   $root = Join-Path $workspace "w$i"
   if ($i -gt 0) { git -C $first worktree add --quiet --detach $root $revisions[$i] }
   git -C $root rev-parse --short HEAD
   $nested = Join-Path $root '.claude-shared'
   if (Test-Path -LiteralPath $nested) { throw 'Expected no existing shared checkout' }
   git init -q $nested
   Write-StudyFile '.claude-shared/.gitignore' "Hidden.cs`n"
   Write-StudyFile '.claude-shared/Hidden.cs' 'class NestedIgnored {}'
   Write-StudyFile '.claude-shared/Added.cs' 'class NestedAdded {}'
   Write-StudyFile '.claude-shared/loose.lock' 'allowed only in nested checkout'
   Write-StudyFile '.claude-shared/Nested.cs' 'class NestedTracked {}'
   git -C $nested add -- Nested.cs .gitignore
   Write-StudyFile 'study/.gitignore' "*.generated.cs`n!Keep.generated.cs`n"
   Write-StudyFile 'study/Keep.generated.cs' 'class Unignored {}'
   Write-StudyFile 'study/Drop.generated.cs' 'class Ignored {}'
   Write-StudyFile 'study/Tracked.generated.cs' 'class Tracked {}'
   Write-StudyFile 'study/Removed.cs' 'class Removed {}'
   Write-StudyFile 'study/Edited.cs' 'class StagedButChanged {}'
   Write-StudyFile 'study/Order.cs' "namespace Sample; class Order {`n   public void Save() {} `n}`n"
   git -C $root add -f -- study/Tracked.generated.cs study/Edited.cs study/Removed.cs study/Order.cs
   $removed = (Resolve-Path -LiteralPath (Join-Path $root 'study/Removed.cs')).Path
   if ($removed -ne "$base\data\w$i\study\Removed.cs") { throw "Unexpected fixture path $removed" }
   Remove-Item -LiteralPath $removed
   Write-StudyFile 'study/Edited.cs' "class SavedVersion$i {}"
   Write-StudyFile 'study/Both.cs' "class Branches {`n#if DEBUG`n void TraceOrder() {}`n#elif TEST`n void TraceOrder() {}`n#else`n void TraceOrder() {}`n#endif`n}"
   Write-StudyFile 'src/Sample/obj/Generated.cs' 'class Output {}'
   Write-StudyFile 'src/Sample/bin/Output.cs' 'class Output {}'
   Write-StudyFile 'study/New File å.cs' 'class Untracked {}'
   Write-StudyFile 'src/Sample/bin/Tracked.cs' 'class TrackedInOutput {}'
   git -C $root add -f -- src/Sample/bin/Tracked.cs
   git -C $root ls-files --cached --others --exclude-standard -- study/ src/Sample/
   git -C $nested ls-files --cached --others --exclude-standard
}
