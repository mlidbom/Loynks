# libgit2 1.9.8 recognises relative worktrees directly. Give this build its own
# filename so a host's LibGit2Sharp can load its own ABI and keep its settings.
param([Parameter(Mandatory)][ValidateSet('x64', 'x86', 'arm64')][string[]]$Architecture)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$commit = '22ebbe6b04048de51b74d4735de48503f9f3a7b6'
$hash = '91E45CE5837F5C4045D6AB020073D87C4948738E66FE0A7659D6310F72A52BCC'
$library = 'loynks-git2-1-9-8'
$output = [IO.Directory]::CreateDirectory("$PSScriptRoot/obj/native").FullName
$work = [IO.Directory]::CreateTempSubdirectory('LoynksGit-').FullName
try {
   $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
   $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.CMake.Project -property installationPath
   if (!$vs) { throw 'Building Loynks from source needs Visual Studio C++ tools with CMake.' }
   $cmake = "$vs/Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe"

   $archive = "$work/libgit2.tar.gz"
   Invoke-WebRequest "https://codeload.github.com/libgit2/libgit2/tar.gz/$commit" -OutFile $archive
   if ((Get-FileHash -LiteralPath $archive).Hash -ne $hash) { throw 'Unexpected libgit2 source archive.' }

   # Include the corresponding source, licenses and build script with the package.
   # Exclude upstream's test repositories and examples from the build and archive.
   $folder = "libgit2-$commit"
   $source = "$work/$folder"
   $inputs = 'CMakeLists.txt', 'cmake', 'deps', 'include', 'src', 'COPYING', 'AUTHORS', 'README.md'
   $paths = $inputs | ForEach-Object { "$folder/$_" }
   tar -xf $archive -C $work @paths
   tar -czf "$output/libgit2-source.tar.gz" -C $work $folder -C $PSScriptRoot Build-Git.ps1
   Copy-Item -LiteralPath "$source/COPYING", "$source/AUTHORS" -Destination $output

   foreach ($platform in $Architecture) {
      $target = @{ x64 = 'x64'; x86 = 'Win32'; arm64 = 'ARM64' }[$platform]
      $build = "$work/$platform"
      & $cmake -S $source -B $build -A $target "-DLIBGIT2_FILENAME=$library" -DBUILD_TESTS=OFF -DBUILD_CLI=OFF `
         -DUSE_BUNDLED_ZLIB=ON -DREGEX_BACKEND=builtin -DUSE_SSH=OFF -DUSE_HTTPS=OFF -DUSE_SHA256=Builtin "-DCMAKE_C_FLAGS=/MP4"
      & $cmake --build $build --config Release --target libgit2package --parallel 2 -- -lowPriority "-verbosity:quiet"
      $destination = [IO.Directory]::CreateDirectory("$output/win-$platform")
      Copy-Item -LiteralPath "$build/Release/$library.dll" -Destination $destination.FullName
   }
} finally {
   $temporary = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())
   if ([IO.Path]::GetDirectoryName((Resolve-Path -LiteralPath $work).Path) -ne $temporary) {
      throw "Unexpected build path $work"
   }
   Remove-Item -LiteralPath $work -Recurse -Force
}
