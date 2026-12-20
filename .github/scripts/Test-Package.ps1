# Restore an exact version from the candidate directory or the live feed. Both paths use
# an empty packages directory and compare the restored bytes with the artifact under test.
param(
   [Parameter(Mandatory)][string]$PackageDirectory,
   [switch]$Published
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$packages = @(Get-ChildItem -LiteralPath $PackageDirectory -File -Filter '*.nupkg')
if ($packages.Count -ne 1) { throw "Expected one Loynks package, found $($packages.Count)." }
$package = $packages[0]
$archive = [IO.Compression.ZipFile]::OpenRead($package.FullName)
try {
   foreach ($file in 'Loynks.dll', 'Loynks.xml', 'Loynks.Git.dll', 'Loynks.Git.xml') {
      if (!$archive.GetEntry("lib/net11.0/$file")) { throw "Missing $file." }
   }
   foreach ($file in 'COPYING', 'AUTHORS', 'libgit2-source.tar.gz') {
      if (!$archive.GetEntry("libgit2/$file")) { throw "Missing libgit2 $file." }
   }
   # A local build only needs the developer's architecture. CI builds the complete package.
   if ($env:GITHUB_ACTIONS -or $Published) {
      foreach ($platform in 'x64', 'x86', 'arm64') {
         if (!$archive.GetEntry("runtimes/win-$platform/native/loynks-git2-1-9-8.dll")) { throw "Missing Git for $platform." }
      }
   }
   $reader = [IO.StreamReader]::new($archive.GetEntry('Loynks.nuspec').Open())
   try { $metadata = ([xml]$reader.ReadToEnd()).package.metadata }
   finally { $reader.Dispose() }
} finally {
   $archive.Dispose()
}
$version = $metadata.version
if ($metadata.id -cne 'Loynks' -or $package.Name -cne "Loynks.$version.nupkg") { throw 'Unexpected package identity.' }
if ($metadata.dependencies.group.dependency.id -contains 'Loynks.Git') { throw 'Loynks.Git must ship inside Loynks.' }

$root = (Resolve-Path "$PSScriptRoot/../..").Path
$work = [IO.Directory]::CreateTempSubdirectory('LoynksConsumer-').FullName
try {
   $app = [IO.Directory]::CreateDirectory("$work/Consumer").FullName
   Copy-Item -Path "$PSScriptRoot/PackageConsumer/*" -Destination $app
   $checkout = [IO.Directory]::CreateDirectory("$work/Shop").FullName
   $linked = "$work/Shop-linked"
   git -C $checkout init --quiet
   Copy-Item -LiteralPath "$root/src/Loynks.Specifications/FixtureSolutions/Shop/Shop.Purchasing/Purchases.cs" -Destination $checkout
   git -C $checkout add -- Purchases.cs
   git -C $checkout -c user.name=Shop -c user.email=shop@example.invalid commit --quiet --no-gpg-sign -m 'Create Shop'
   git -C $checkout worktree add --quiet --detach --relative-paths $linked
   if ((git -C $checkout config --bool extensions.relativeWorktrees) -ne 'true') { throw 'Expected relative worktrees.' }
   foreach ($folder in $checkout, $linked) {
      # Tracked files remain visible even if a later rule ignores them.
      'Purchases.cs', 'Ignored.cs' | Set-Content -LiteralPath "$folder/.gitignore"
      'class Ignored {}' | Set-Content -LiteralPath "$folder/Ignored.cs"
   }
   'class LinkedOnly {}' | Set-Content -LiteralPath "$linked/LinkedOnly.cs"

   # An exact mapping keeps Loynks on the source under test. Other packages use the usual feeds.
   $config = [xml](Get-Content -Raw -LiteralPath "$root/NuGet.Config")
   $source = 'lidbom-releases'
   if (!$Published) {
      $source = 'candidate'
      $entry = $config.CreateElement('add')
      $entry.SetAttribute('key', $source)
      $entry.SetAttribute('value', $package.DirectoryName)
      [void]$config.configuration.packageSources.AppendChild($entry)
      $mapping = $config.CreateElement('packageSource')
      $mapping.SetAttribute('key', $source)
      [void]$config.configuration.packageSourceMapping.AppendChild($mapping)
   }
   $pattern = $config.CreateElement('package')
   $pattern.SetAttribute('pattern', 'Loynks')
   [void]$config.SelectSingleNode("//packageSource[@key='$source']").AppendChild($pattern)
   $config.Save("$work/NuGet.Config")

   $consumer = "$app/Consumer.csproj"
   # Start each consumer in a fresh process. The first references only Loynks.
   foreach ($case in @{}, @{ Threading = '0.30.0' }, @{ Threading = '0.31.0' }, @{ Threading = '0.32.0' }, @{ WithLibGit2Sharp = 'true' }) {
      $threading = $case.Threading
      $properties = @("-p:LoynksVersion=$version", "-p:ThreadingVersion=$threading", "-p:WithLibGit2Sharp=$($case.WithLibGit2Sharp)")
      dotnet restore $consumer --configfile "$work/NuGet.Config" --packages "$work/packages" @properties -p:TreatWarningsAsErrors=true
      $installed = "$work/packages/loynks/$version/loynks.$version.nupkg"
      if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $package.FullName).Hash) {
         throw 'The restored package differs from the tested artifact.'
      }
      dotnet build -maxCpuCount:8 -lowPriority $consumer --configuration Release --no-restore @properties -warnaserror
      $expected = if ($threading) { $threading } else { '0.29.0' }
      $dependencies = Get-Content -Raw "$app/bin/Release/net11.0/Consumer.deps.json" | ConvertFrom-Json
      if (!$dependencies.libraries."Compze.Threading/$expected") { throw "Expected Compze.Threading $expected." }
      dotnet "$app/bin/Release/net11.0/Consumer.dll" $checkout $linked
      Write-Host "Verified Loynks $version from $source with Compze.Threading $expected."
   }
} finally {
   $temporary = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())
   if ([IO.Path]::GetDirectoryName((Resolve-Path -LiteralPath $work).Path) -ne $temporary) {
      throw "Unexpected consumer path $work"
   }
   Remove-Item -LiteralPath $work -Recurse -Force
}
