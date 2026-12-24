using System.Diagnostics;

/// <summary>
/// A disposable clone of a repository with several worktrees, all at the same commit.
/// The one to delete also has as many ignored files as a build leaves.
/// </summary>
sealed class BuiltWorktrees(string directory, string source, int kept, int ignoredFiles)
{
   const int FilesPerOutputFolder = 8; // Cloyt's 74,000 ignored files are in 9,200 folders.
   readonly string _source = source;
   readonly int _kept = kept;
   readonly int _ignoredFiles = ignoredFiles;

   public string Main { get; } = Path.Combine(directory, "main");
   public string Linked { get; } = Path.Combine(directory, "linked");
   public string Deleted => Path.Combine(Linked, "deleted");

   public async Task CreateAsync()
   {
      if (!Directory.Exists(Main))
      {
         Directory.CreateDirectory(Linked);
         await GitAsync(directory, "clone", "--quiet", "--shared", _source, Main);
         await Task.WhenAll(Enumerable.Range(0, _kept).Select(i => AddWorktreeAsync(Path.Combine(Linked, "kept-" + i))));
      }
      await AddWorktreeAsync(Deleted);
      WriteBuildOutput();
   }

   Task AddWorktreeAsync(string path) => GitAsync(Main, "worktree", "add", "--quiet", "--detach", path);

   void WriteBuildOutput()
   {
      var csprojs = Directory.GetFiles(Deleted, "*.csproj", SearchOption.AllDirectories);
      Parallel.For(0, _ignoredFiles / FilesPerOutputFolder, i =>
      {
         var output = Path.Combine(Path.GetDirectoryName(csprojs[i % csprojs.Length])!, i % 2 == 0 ? "bin" : "obj", "Debug", $"copied-{i}");
         Directory.CreateDirectory(output);
         for (var file = 0; file < FilesPerOutputFolder; file++) File.WriteAllText(Path.Combine(output, $"Copied.Output.{file}.dll"), "output");
      });
   }

   public Task DeleteAsync() => GitAsync(Main, "worktree", "remove", "--force", Deleted);

   /// <summary>A C# file that every worktree has.</summary>
   public async Task<string> SharedFileAsync() => (await GitAsync(Main, "ls-files", "--", "*.cs")).Split('\n')[0];

   static async Task<string> GitAsync(string folder, params string[] arguments)
   {
      var start = new ProcessStartInfo("git")
      {
         WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
      };
      foreach (var argument in arguments) start.ArgumentList.Add(argument);
      using var git = Process.Start(start)!;
      var output = git.StandardOutput.ReadToEndAsync();
      var errors = git.StandardError.ReadToEndAsync();
      await git.WaitForExitAsync();
      return git.ExitCode == 0 ? await output : throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed. {await errors}");
   }
}
