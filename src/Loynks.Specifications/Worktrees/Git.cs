using System.Diagnostics;
using System.Text;

namespace Loynks.Specifications.Worktrees;

/// <summary>Runs the installed Git independently of the library Loynks uses to read the checkout.</summary>
static class Git
{
   public static async Task<string> Run(string directory, params string[] arguments)
   {
      var start = new ProcessStartInfo("git")
      {
         WorkingDirectory = directory,
         UseShellExecute = false,
         CreateNoWindow = true,
         RedirectStandardError = true,
         RedirectStandardOutput = true,
         StandardOutputEncoding = Encoding.UTF8
      };

      // A test run from a Git hook must never inherit the caller's index or working tree.
      foreach (var key in start.Environment.Keys.Where(it => it.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToArray())
         start.Environment.Remove(key);
      start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
      start.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(directory, ".no-global-config");
      start.Environment["GIT_TERMINAL_PROMPT"] = "0";
      foreach (var argument in arguments) start.ArgumentList.Add(argument);

      using var process = Process.Start(start)!;
      var output = process.StandardOutput.ReadToEndAsync();
      var errors = process.StandardError.ReadToEndAsync();
      await process.WaitForExitAsync();
      if (process.ExitCode != 0)
         throw new InvalidOperationException($"git {string.Join(' ', arguments)} failed in {directory}. {await errors}");
      return await output;
   }
}
