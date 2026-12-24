using System.Text.Json;
using Loynks;

// One index with one size of buffer. For each line it receives, it writes what it has read since the last one.
var folder = args[0];
Environment.SetEnvironmentVariable("TEMP", args[1]);
Environment.SetEnvironmentVariable("TMP", args[1]);
using var index = await SourceIndex.WatchAsync(new SourceIndexConfig([new(folder)]));
await index.CatchUpAsync();
Console.WriteLine("ready");
while (Console.ReadLine() is not null) Console.WriteLine(JsonSerializer.Serialize(ReadLog.TakeAll()));
