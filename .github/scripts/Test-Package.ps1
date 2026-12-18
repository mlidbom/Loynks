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
   git -C $checkout init --quiet
   Copy-Item -LiteralPath "$root/src/Loynks.Specifications/FixtureSolutions/Shop/Shop.Purchasing/Purchases.cs" -Destination $checkout
   'Ignored.cs' | Set-Content -LiteralPath "$checkout/.gitignore"
   'class Ignored {}' | Set-Content -LiteralPath "$checkout/Ignored.cs"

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
   # Test NuGet's default resolution and each newer supported minor explicitly.
   foreach ($threading in '', '0.30.0', '0.31.0') {
      $properties = @("-p:LoynksVersion=$version", "-p:ThreadingVersion=$threading")
      dotnet restore $consumer --configfile "$work/NuGet.Config" --packages "$work/packages" @properties -p:TreatWarningsAsErrors=true
      $installed = "$work/packages/loynks/$version/loynks.$version.nupkg"
      if ((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $package.FullName).Hash) {
         throw 'The restored package differs from the tested artifact.'
      }
      dotnet build -maxCpuCount:8 -lowPriority $consumer --configuration Release --no-restore @properties -warnaserror
      $expected = if ($threading) { $threading } else { '0.29.0' }
      $dependencies = Get-Content -Raw "$app/bin/Release/net11.0/Consumer.deps.json" | ConvertFrom-Json
      if (!$dependencies.libraries."Compze.Threading/$expected") { throw "Expected Compze.Threading $expected." }
      dotnet "$app/bin/Release/net11.0/Consumer.dll" $checkout
      Write-Host "Verified Loynks $version from $source with Compze.Threading $expected."
   }
} finally {
   $temporary = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())
   if ([IO.Path]::GetDirectoryName((Resolve-Path -LiteralPath $work).Path) -ne $temporary) {
      throw "Unexpected consumer path $work"
   }
   Remove-Item -LiteralPath $work -Recurse -Force
}
