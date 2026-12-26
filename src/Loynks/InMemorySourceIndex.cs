using Compze.Threading.ResourceAccess;
using Loynks.Indexing;
using Declaration = Loynks.Indexing.CSharpDeclarations.Declaration;

namespace Loynks;

/// <summary>
/// A <see cref="SourceIndex"/> for client specifications. Supply only the files and declarations
/// the scenario needs. No files are opened, parsed or watched, even for an absolute path.
/// </summary>
/// <example>
/// <code>
/// using var index = new InMemorySourceIndex();
/// index.AddFile(@"C:\Shop\Terms.md");
/// index.AddMethod("Shop.Order.Save", @"C:\Shop\Order.cs", line: 7);
/// var context = index.ForDirectory(@"C:\Shop");
/// </code>
/// </example>
public sealed class InMemorySourceIndex : SourceIndex, ILinkSource
{
   readonly IThreadShared<State> _state = IThreadShared.New(new State());
   readonly LinkSubscriptions _subscriptions = new();

   sealed class State
   {
      public IndexedSources? Snapshot { get; set; } = IndexedSources.Empty;
      public IndexedSources Current => Snapshot ?? throw new ObjectDisposedException(nameof(InMemorySourceIndex));
   }

   IReadOnlyCollection<WatchFolderConfig> ILinkSource.Folders => [];
   IndexedSources ILinkSource.Current => _state.Locked(it => it.Current);
   LinkSubscriptions ILinkSource.Subscriptions => _subscriptions;
   ExternalFiles? ILinkSource.ExternalFiles => null;

   /// <inheritdoc/>
   public override SnameFilterConfig SnameFilter
   {
      get;
      set
      {
         ThrowIfDisposed();
         if (Interlocked.Exchange(ref field, value) != value) _subscriptions.NotifySymbolContexts();
      }
   } = new();

   /// <summary>Adds a file by absolute path. Existing declarations in it are preserved.</summary>
   public void AddFile(string filePath) => Edit(filePath, before => before ?? CSharpDeclarations.Empty);

   /// <summary>
   /// Adds a repository with a worktree in each of the folders. A file with the same path in several of them is then one
   /// <see cref="SearchHit"/>.
   /// </summary>
   public void AddRepository(params IReadOnlyList<string> worktrees)
   {
      var roots = worktrees.Select(it => new WatchFolderConfig(it).FullPath).ToArray();
      Change(update =>
      {
         foreach (var root in roots) update.AddCheckout(root, repositoryPath: roots[0]);
      });
   }

   /// <summary>Removes the file and all its declarations, including from previously drawn links.</summary>
   public void RemoveFile(string filePath) => Edit(filePath, _ => null);

   /// <summary>Adds a method and its file. Supply a qualified signature to distinguish overloads in a picker.</summary>
   public void AddMethod(string fname, string filePath, int line, int column = 1, string? signature = null) =>
      AddSymbol(fname, filePath, new LinkKind.Symbol.Member.Method(), new FilePosition(line, column), signature ?? fname + "()");

   /// <summary>Adds a class and its namespace. Use <see cref="AddSymbol"/> for other kinds of type.</summary>
   public void AddType(string fname, string filePath, int line, int column = 1) =>
      AddSymbol(fname, filePath, new LinkKind.Symbol.Type.Class(), new FilePosition(line, column));

   /// <summary>Adds a C# declaration and its file. Several declarations can share a spelling.</summary>
   /// <param name="fname">Qualified spelling for matching, such as <c>Shop.Order.Id</c>.</param>
   /// <param name="filePath">Absolute path. No directory needs to exist.</param>
   /// <param name="kind">The declared type or member kind.</param>
   /// <param name="position">The one-based declaration position.</param>
   /// <param name="signature">Qualified text to show in a picker. Defaults to <paramref name="fname"/>.</param>
   /// <param name="declaringNamespace">
   /// For a type, defaults to everything before its last dot. Supply the actual namespace for nested types.
   /// Each namespace segment links to the supplied position of its first type in that file.
   /// </param>
   public void AddSymbol(string fname, string filePath, LinkKind.Symbol kind, FilePosition position,
                         string? signature = null, string? declaringNamespace = null)
   {
      if (!string.IsNullOrEmpty(declaringNamespace) && !fname.StartsWith(declaringNamespace + ".", StringComparison.Ordinal))
         throw new ArgumentException("The qualified type must begin with the supplied namespace.", nameof(declaringNamespace));

      Edit(filePath, before =>
      {
         var items = before?.Declarations.ToList() ?? [];
         if (kind is LinkKind.Symbol.Type)
         {
            var namespaceLength = declaringNamespace?.Length ?? Math.Max(0, fname.LastIndexOf('.', StringComparison.Ordinal));
            for (var i = 1; i <= namespaceLength; i++)
            {
               if (fname[i] != '.') continue;
               var prefix = fname[..i];
               if (!items.Any(it => it.Kind is LinkKind.Namespace && it.Fname == prefix))
                  items.Add(new Declaration(prefix, new LinkKind.Namespace(), position, prefix));
            }
         }
         items.Add(new Declaration(fname, kind, position, signature ?? fname));
         return new CSharpDeclarations(null, items);
      });
   }

   void Edit(string filePath, Func<CSharpDeclarations?, CSharpDeclarations?> change)
   {
      if (!Path.IsPathFullyQualified(filePath)) throw new ArgumentException("Expected an absolute file path.", nameof(filePath));
      var fullPath = Path.GetFullPath(filePath);
      Change(update =>
      {
         var path = update.SpellingsOf(fullPath).FirstOrDefault() ?? fullPath;
         update.SetFile(path, change(update.At(path)));
      });
   }

   void Change(Action<IndexedSources.Update> change)
   {
      var notify = _state.Locked(state =>
      {
         var previous = state.Current;
         var update = new IndexedSources.Update(previous);
         change(update);
         var next = update.Complete();
         state.Snapshot = next;
         return _subscriptions.ForChanges(previous, next, update.ChangedPaths);
      });
      notify?.Invoke();
   }

   /// <summary>The given directory and its descendants are local. Other supplied files remain available across folders.</summary>
   public override ILinkContext ForDirectory(string workingDirectory, IReadOnlyDictionary<string, string>? variables = null)
   {
      ThrowIfDisposed();
      return new LinkContext(this, new WatchFolderConfig(workingDirectory).FullPath, variables);
   }

   /// <inheritdoc/>
   public override ILinkContext ForAbsolutePaths(IReadOnlyDictionary<string, string>? variables = null)
   {
      ThrowIfDisposed();
      return new LinkContext(this, null, variables);
   }

   /// <summary>All supplied changes are visible immediately.</summary>
   public override Task CatchUpAsync(CancellationToken cancellationToken = default)
   {
      ThrowIfDisposed();
      return cancellationToken.IsCancellationRequested ? Task.FromCanceled(cancellationToken) : Task.CompletedTask;
   }

   /// <inheritdoc/>
   public override IReadOnlyList<IndexingIssue> GetDiagnostics() => _state.Locked(it => it.Current.Issues);

   void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_state.Locked(it => it.Snapshot == null), this);

   /// <inheritdoc/>
   public override void Dispose() => _state.Locked(it => it.Snapshot = null);
}
