param(
   [Parameter(Mandatory)][string]$Directory,
   [Parameter(Mandatory)][ValidateSet('prepare', 'released', 'candidate')][string]$Mode,
   [int]$Copies = 13,
   [int]$Files = 1000,
   [int]$Moved = 120
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$base = (Resolve-Path -LiteralPath $Directory).Path
$temp = [IO.Path]::TrimEndingDirectorySeparator((Resolve-Path -LiteralPath $env:TEMP).Path)
if (!$base.StartsWith("$temp\", [StringComparison]::OrdinalIgnoreCase)) { throw 'Use an isolated directory under TEMP.' }
$main = Join-Path $base 'trees/main'
$incoming = Join-Path $base 'incoming'
if ($Mode -eq 'prepare') {
   if ((Test-Path $main) -or (Test-Path $incoming)) { throw 'Use a new fixture directory.' }
   git init --quiet $main
   [void][IO.Directory]::CreateDirectory($incoming)
   foreach ($i in 1..$Files) {
      $path = Join-Path $main "Item$i.cs"
      [IO.File]::WriteAllText($path, "namespace Store.Sales; class Item$i { public void Save() {} }")
   }
   git -C $main add .
   git -C $main -c user.name=Fixture -c user.email=fixture@example.invalid -c commit.gpgsign=false commit --quiet -m 'Create the store' -m 'Give every checkout the same source files.'
   for ($i = 1; $i -lt $Copies; $i++) {
      git -C $main worktree add --quiet --detach "$base/trees/copy-$i" HEAD
   }
   foreach ($i in 1..$Moved) {
      [IO.File]::WriteAllText("$incoming/Incoming$i.cs", "namespace Store.Sales; class Incoming$i { public void Save() {} }")
   }
   return
}

$repo = (Resolve-Path "$PSScriptRoot/../../..").Path
$dir = [IO.Directory]::CreateDirectory("$base/$Mode").FullName
$config = (Get-Content -Raw "$repo/NuGet.Config").Replace('<package pattern="Compze.*" />', '<package pattern="Compze.*" /><package pattern="Loynks" />')
$config | Set-Content -LiteralPath "$dir/NuGet.Config"
$constants = if ($Mode -eq 'candidate') { ';CANDIDATE' }
$reference = if ($Mode -eq 'released') {
   '<PackageReference Include="Loynks" Version="[0.3.0-alpha]" />'
} else {
   "<ProjectReference Include='$repo/src/Loynks/Loynks.csproj' /><ProjectReference Include='$repo/src/Loynks.Git/Loynks.Git.csproj' />"
}
@"
<Project Sdk="Microsoft.NET.Sdk">
   <PropertyGroup>
      <TargetFramework>net11.0</TargetFramework>
      <OutputType>Exe</OutputType>
      <ImplicitUsings>enable</ImplicitUsings>
      <Nullable>enable</Nullable>
      <DefineConstants>`$(DefineConstants)$constants</DefineConstants>
   </PropertyGroup>
   <ItemGroup>
      $reference
      <PackageReference Include="Compze.Threading" Version="[0.30.0]" />
      <PackageReference Include="Avalonia.Desktop" Version="12.1.5" />
      <PackageReference Include="Avalonia.Themes.Fluent" Version="12.1.5" />
      <Compile Include="$PSScriptRoot/EditTrial.cs" />
   </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath "$dir/Trial.csproj"
dotnet build -maxCpuCount:8 -lowPriority "$dir/Trial.csproj" -c Release -warnaserror --nologo -v:q
$original = $env:TEMP
$originalTmp = $env:TMP
try {
   $env:TEMP = $env:TMP = [IO.Directory]::CreateDirectory("$base/cache").FullName
   $out = Join-Path $base ("$Mode-" + [guid]::NewGuid().ToString('N') + '.json')
   python -I "$PSScriptRoot/../StartupPauses/TrialDesktop.py" (Get-Command dotnet.exe).Source "$dir/bin/Release/net11.0/Trial.dll" $base $Mode $out
   Get-Content -LiteralPath $out | Tee-Object -FilePath "$base/samples.jsonl" -Append
} finally {
   $env:TEMP = $original
   $env:TMP = $originalTmp
}
